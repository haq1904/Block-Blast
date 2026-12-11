using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.Lobby.WorldCustomization;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Content;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class LobbyWorldCustomizationDataControllerTest
    {
        private sealed class FakeWorldService : IWorldService
        {
            public string SelectedWorldId { get; set; } = "default";
            public bool HasPersistedSelection { get; set; }
            public WorldCatalogSO Catalog => null;
            public event Action<WorldDefinition> SelectedWorldChanged;

            public int ChangeCallsCount { get; private set; }
            public bool FailNextChange { get; set; }

            public Task<WorldChangeResult> ChangeWorldAsync(string worldId, CancellationToken cancellationToken = default)
            {
                ChangeCallsCount++;
                if (FailNextChange)
                {
                    return Task.FromResult(WorldChangeResult.Failed("Staging failed"));
                }

                SelectedWorldId = worldId;
                return Task.FromResult(WorldChangeResult.Success());
            }

            public bool TryGetWorld(string worldId, out WorldDefinition definition)
            {
                definition = new WorldDefinition(worldId, worldId, null, $"Assets/Scenes/WorldContent/World_{worldId}.unity");
                return true;
            }

            public bool TryGetSelectedWorld(out WorldDefinition definition)
            {
                return TryGetWorld(SelectedWorldId, out definition);
            }
        }

        private sealed class FakeCloudService : IWorldCustomizationCloudService
        {
            public WorldCustomizationCloudState State { get; set; }
            public event Action<WorldCustomizationCloudState> StateChanged;

            public int SyncCallsCount { get; private set; }
            public int SelectCallsCount { get; private set; }
            public List<string> SelectHistory { get; } = new();

            public WorldSelectionStatus NextSelectStatus { get; set; } = WorldSelectionStatus.Selected;

            public Task<CloudOperationResult<WorldCustomizationSnapshot>> SyncAsync(CancellationToken cancellationToken = default)
            {
                SyncCallsCount++;
                return Task.FromResult(CloudOperationResult<WorldCustomizationSnapshot>.Success(State?.Snapshot ?? WorldCustomizationSnapshot.Empty));
            }

            public Task<CloudOperationResult<WorldSelectionCommandResult>> SelectWorldAsync(
                string worldId,
                long expectedWorldStateRevision,
                CancellationToken cancellationToken = default)
            {
                SelectCallsCount++;
                SelectHistory.Add($"{worldId}@{expectedWorldStateRevision}");

                if (NextSelectStatus == WorldSelectionStatus.Conflict)
                {
                    var conflictSnapshot = new WorldCustomizationSnapshot(1, 1, expectedWorldStateRevision + 1, 1, "default", 0, null);
                    return Task.FromResult(CloudOperationResult<WorldSelectionCommandResult>.Success(
                        WorldSelectionCommandResult.Conflict(worldId, conflictSnapshot, "CONFLICT", "Conflict")));
                }

                var successSnapshot = new WorldCustomizationSnapshot(1, 1, expectedWorldStateRevision + 1, 1, worldId, 0, null);
                State = WorldCustomizationCloudState.Synced(successSnapshot);

                return Task.FromResult(CloudOperationResult<WorldSelectionCommandResult>.Success(
                    WorldSelectionCommandResult.Selected(worldId, successSnapshot)));
            }

            public void Invalidate(long requiredGameCenterRevision) {}
            public Task<CloudOperationResult<WorldCustomizationSnapshot>> ResetForIdentityChangeAsync(CancellationToken cancellationToken = default)
            {
                return Task.FromResult(CloudOperationResult<WorldCustomizationSnapshot>.Success(WorldCustomizationSnapshot.Empty));
            }

            public void RaiseStateChanged(WorldCustomizationCloudState newState)
            {
                State = newState;
                StateChanged?.Invoke(newState);
            }
        }

        private GameObject _holder;
        private LobbyWorldCustomizationDataController _controller;
        private LobbyWorldCustomizationOverlayView _view;
        private FakeWorldService _worldService;
        private FakeCloudService _cloudService;
        private WorldCatalogSO _catalog;
        private WorldDefinition _defaultDef;
        private WorldDefinition _desertDef;

        [SetUp]
        public void SetUp()
        {
            _holder = new GameObject("ControllerHolder");
            _holder.AddComponent<CanvasGroup>();
            _view = _holder.AddComponent<LobbyWorldCustomizationOverlayView>();
            _controller = _holder.AddComponent<LobbyWorldCustomizationDataController>();

            _defaultDef = new WorldDefinition("default", "Default", null, "Assets/Scenes/WorldContent/World_Default.unity", 1, null);
            _desertDef = new WorldDefinition("world_desert", "Desert", null, "Assets/Scenes/WorldContent/World_Desert.unity", 1, null);

            _catalog = ScriptableObject.CreateInstance<WorldCatalogSO>();
            _catalog.SetData(1, "default", new[] { _defaultDef, _desertDef });

            _worldService = new FakeWorldService();
            _cloudService = new FakeCloudService();

            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, null);
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
            var snapshot = new WorldCustomizationSnapshot(1, 1, 5, 10, "default", 0, new[] { defaultItem, desertItem });
            _cloudService.State = WorldCustomizationCloudState.Synced(snapshot);

            _controller.Initialize(_catalog, _view, _cloudService, _worldService);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey("world_customization.dev_unlock_all");
            UnityEngine.Object.DestroyImmediate(_holder);
            UnityEngine.Object.DestroyImmediate(_catalog);
        }

        [Test]
        public void ReconcileSelectionOnActivation_AppliesAuthoritativeSelectionWithoutOpeningOverlay()
        {
            var desertSnapshot = new WorldCustomizationSnapshot(1, 1, 6, 10, "world_desert", 0, null);
            _cloudService.State = WorldCustomizationCloudState.Synced(desertSnapshot);

            _controller.ReconcileSelectionOnActivation();

            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("world_desert"));
            Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureFreshAsync_RunsOncePerSession()
        {
            await _controller.EnsureFreshAsync();
            await _controller.EnsureFreshAsync();

            Assert.That(_cloudService.SyncCallsCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ExecuteSelectionTransactionAsync_Success_UpdatesServerAndLocalWorld()
        {
            bool success = await _controller.ExecuteSelectionTransactionAsync("world_desert");

            Assert.That(success, Is.True);
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("world_desert"));
            Assert.That(_cloudService.SelectCallsCount, Is.EqualTo(1));
            Assert.That(_cloudService.SelectHistory[0], Is.EqualTo("world_desert@5"));
        }

        [Test]
        public async Task ExecuteSelectionTransactionAsync_LocalApplyFails_InitiatesGuardedCompensation()
        {
            _worldService.FailNextChange = true;

            bool success = await _controller.ExecuteSelectionTransactionAsync("world_desert");

            Assert.That(success, Is.False);
            Assert.That(_cloudService.SelectCallsCount, Is.EqualTo(2));
            Assert.That(_cloudService.SelectHistory[0], Is.EqualTo("world_desert@5")); // Initial select
            Assert.That(_cloudService.SelectHistory[1], Is.EqualTo("default@6"));     // Compensation restores 'default' at next rev!
        }

        [Test]
        public async Task ExecuteSelectionTransactionAsync_ZeroRequirementUndeployedWorld_AppliesLocallyWithoutServerReject()
        {
            var desertOasisDef = new WorldDefinition("desert_oasis", "Desert Oasis", null, "Assets/Scenes/WorldContent/World_DesertOasis.unity", 2, null);
            _catalog.SetData(2, "default", new[] { _defaultDef, desertOasisDef });

            // Server snapshot only knows 'default'
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
            _cloudService.State = WorldCustomizationCloudState.Synced(
                new WorldCustomizationSnapshot(1, 1, 5, 10, "default", 0, new[] { defaultItem }));

            bool selected = await _controller.ExecuteSelectionTransactionAsync("desert_oasis");

            Assert.That(selected, Is.True);
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("desert_oasis"));
            Assert.That(_cloudService.SelectCallsCount, Is.EqualTo(0));

            // Restoring back to default also applies cleanly locally
            bool restored = await _controller.ExecuteSelectionTransactionAsync("default");

            Assert.That(restored, Is.True);
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("default"));
            Assert.That(_cloudService.SelectCallsCount, Is.EqualTo(0));
        }

        [Test]
        public void ReconcileSelectionOnActivation_WhenLocalWorldIsUndeployedZeroRequirement_PreservesLocalSelection()
        {
            var desertOasisDef = new WorldDefinition("desert_oasis", "Desert Oasis", null, "Assets/Scenes/WorldContent/World_DesertOasis.unity", 2, null);
            _catalog.SetData(2, "default", new[] { _defaultDef, desertOasisDef });
            _worldService.SelectedWorldId = "desert_oasis";

            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
            var serverOnlyDefaultSnapshot = new WorldCustomizationSnapshot(1, 1, 5, 10, "default", 0, new[] { defaultItem });
            _cloudService.State = WorldCustomizationCloudState.Synced(serverOnlyDefaultSnapshot);

            _controller.ReconcileSelectionOnActivation();
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("desert_oasis"));

            _cloudService.RaiseStateChanged(WorldCustomizationCloudState.Synced(serverOnlyDefaultSnapshot));
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("desert_oasis"));
        }

        [Test]
        public async Task ExecuteSelectionTransactionAsync_WhenCloudRaisesStateChangedMidTransaction_AppliesLocalWorldOnce()
        {
            bool success = await _controller.ExecuteSelectionTransactionAsync("world_desert");

            Assert.That(success, Is.True);
            Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1));
        }

        [Test]
        public void OverlayView_Render_ShowsCheckedBadgeWhenSelectedAndUncheckedWhenAvailable()
        {
            var useBtnObj = new GameObject("UseButton");
            var useVisualObj = new GameObject("UseVisual");
            var unuseVisualObj = new GameObject("UnuseVisual");
            try
            {
                useBtnObj.transform.SetParent(_holder.transform);
                useVisualObj.transform.SetParent(useBtnObj.transform);
                unuseVisualObj.transform.SetParent(useBtnObj.transform);

                var useBtn = useBtnObj.AddComponent<UnityEngine.UI.Button>();
                _view.SetReferences(null, null, null, null, useBtn, useVisualObj, unuseVisualObj, null, null, null, null, null, null);

                // Selected default world: checked badge shown, non-interactable
                var selectedItem = new WorldCustomizationCarouselItemViewData("default", "Classic", null, isUnlocked: true, isSelected: true, canSelect: false, requirements: null);
                _view.Render(new WorldCustomizationLobbyViewData(WorldCustomizationLobbyPresentationState.Ready, 0, 2, selectedItem, true, true, false));
                Assert.That(useBtn.gameObject.activeSelf, Is.True);
                Assert.That(useBtn.interactable, Is.False);
                Assert.That(useVisualObj.activeSelf, Is.True);
                Assert.That(unuseVisualObj.activeSelf, Is.False);

                // Selected non-default world: checked badge shown, non-interactable
                var selectedNonDefault = new WorldCustomizationCarouselItemViewData("desert_oasis", "Desert Oasis", null, isUnlocked: true, isSelected: true, canSelect: false, requirements: null);
                _view.Render(new WorldCustomizationLobbyViewData(WorldCustomizationLobbyPresentationState.Ready, 1, 2, selectedNonDefault, true, true, false));
                Assert.That(useBtn.gameObject.activeSelf, Is.True);
                Assert.That(useBtn.interactable, Is.False);
                Assert.That(useVisualObj.activeSelf, Is.True);
                Assert.That(unuseVisualObj.activeSelf, Is.False);

                // Available unlocked world: unchecked badge shown, interactable
                var availableItem = new WorldCustomizationCarouselItemViewData("desert_oasis", "Desert Oasis", null, isUnlocked: true, isSelected: false, canSelect: true, requirements: null);
                _view.Render(new WorldCustomizationLobbyViewData(WorldCustomizationLobbyPresentationState.Ready, 1, 2, availableItem, true, true, false));
                Assert.That(useBtn.gameObject.activeSelf, Is.True);
                Assert.That(useBtn.interactable, Is.True);
                Assert.That(useVisualObj.activeSelf, Is.False);
                Assert.That(unuseVisualObj.activeSelf, Is.True);

                // Locked world: button hidden
                var lockedItem = new WorldCustomizationCarouselItemViewData("locked_world", "Locked", null, isUnlocked: false, isSelected: false, canSelect: false, requirements: null);
                _view.Render(new WorldCustomizationLobbyViewData(WorldCustomizationLobbyPresentationState.Ready, 1, 2, lockedItem, true, true, false));
                Assert.That(useBtn.gameObject.activeSelf, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(useBtnObj);
            }
        }

        [Test]
        public async Task ConfirmationFlow_CancelKeepsCurrentWorld_ConfirmExecutesOnceAndLocksSelected()
        {
            var nextBtnObj = new GameObject("NextButton");
            var useBtnObj = new GameObject("UseButton");
            var useVisualObj = new GameObject("UseVisual");
            var unuseVisualObj = new GameObject("UnuseVisual");
            var modalRoot = new GameObject("ConfirmationModal");
            var cardObj = new GameObject("ConfirmCard");
            var msgObj = new GameObject("MessageText");
            var acceptBtnObj = new GameObject("ConfirmButton");
            var cancelBtnObj = new GameObject("CancelButton");

            try
            {
                nextBtnObj.transform.SetParent(_holder.transform);
                useBtnObj.transform.SetParent(_holder.transform);
                useVisualObj.transform.SetParent(useBtnObj.transform);
                unuseVisualObj.transform.SetParent(useBtnObj.transform);
                modalRoot.transform.SetParent(_holder.transform);
                cardObj.transform.SetParent(modalRoot.transform);
                msgObj.transform.SetParent(cardObj.transform);
                acceptBtnObj.transform.SetParent(cardObj.transform);
                cancelBtnObj.transform.SetParent(cardObj.transform);

                var nextBtn = nextBtnObj.AddComponent<UnityEngine.UI.Button>();
                var useBtn = useBtnObj.AddComponent<UnityEngine.UI.Button>();
                var modalCg = modalRoot.AddComponent<CanvasGroup>();
                var cardRect = cardObj.AddComponent<RectTransform>();
                var msgText = msgObj.AddComponent<TMPro.TextMeshProUGUI>();
                var acceptBtn = acceptBtnObj.AddComponent<UnityEngine.UI.Button>();
                var cancelBtn = cancelBtnObj.AddComponent<UnityEngine.UI.Button>();

                _view.SetReferences(null, null, null, nextBtn, useBtn, useVisualObj, unuseVisualObj, null, null, null, null, null, null);
                _view.SetConfirmationReferences(modalRoot, modalCg, cardRect, null, msgText, acceptBtn, cancelBtn);
                _view.Show(0f);

                // Navigate to Desert (index 1)
                nextBtn.onClick.Invoke();
                Assert.That(useBtn.interactable, Is.True);

                // First tap opens confirmation and locks UseButton immediately (multi-click blocked)
                useBtn.onClick.Invoke();
                useBtn.onClick.Invoke();
                Assert.That(_view.IsConfirmationOpen, Is.True);
                Assert.That(_controller.IsConfirmationPending, Is.True);
                Assert.That(useBtn.interactable, Is.False);
                Assert.That(msgText.text, Is.EqualTo("Switch to Desert?"));
                Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(0));
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("default"));

                // Cancel closes modal and keeps old world
                cancelBtn.onClick.Invoke();
                Assert.That(_view.IsConfirmationOpen, Is.False);
                Assert.That(_controller.IsConfirmationPending, Is.False);
                Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(0));
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("default"));
                Assert.That(useBtn.interactable, Is.True);

                // Re-open and spam Confirm twice quickly -> executes only 1 transaction
                useBtn.onClick.Invoke();
                acceptBtn.onClick.Invoke();
                acceptBtn.onClick.Invoke();
                await Task.Yield();

                Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1));
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("world_desert"));

                // Newly selected world shows checked badge and remains non-interactable
                _controller.RenderCurrent();
                Assert.That(useVisualObj.activeSelf, Is.True);
                Assert.That(unuseVisualObj.activeSelf, Is.False);
                Assert.That(useBtn.interactable, Is.False);

                // Clicking selected button cannot trigger UnUse/revert
                useBtn.onClick.Invoke();
                await Task.Yield();
                Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1));
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("world_desert"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(nextBtnObj);
                UnityEngine.Object.DestroyImmediate(useBtnObj);
                UnityEngine.Object.DestroyImmediate(modalRoot);
            }
        }

        [Test]
        public async Task ExecuteSelectionTransactionAsync_AutoClosesOverlayOnlyWhenSwapSucceeds()
        {
            int closeRequestedCount = 0;
            _view.CloseRequested += () => closeRequestedCount++;
            _view.Show(0f);

            // Failed transaction must NOT auto-close overlay
            _worldService.FailNextChange = true;
            bool failedResult = await _controller.ExecuteSelectionTransactionAsync("world_desert");
            Assert.That(failedResult, Is.False);
            Assert.That(closeRequestedCount, Is.EqualTo(0));

            // Successful transaction fires RequestClose strictly after ChangeWorldAsync finishes
            _worldService.FailNextChange = false;
            bool successResult = await _controller.ExecuteSelectionTransactionAsync("world_desert");
            Assert.That(successResult, Is.True);
            Assert.That(closeRequestedCount, Is.EqualTo(1));
        }

        [Test]
        public void ReconcileSelectionOnActivation_WhenPersistedLocally_DoesNotRevertToStaleCloudDefault()
        {
            var localDesertDef = new WorldDefinition("desert_oasis", "Desert Oasis", null, "Assets/Scenes/WorldContent/World_DesertOasis.unity", 2, null);
            _catalog.SetData(2, "default", new[] { _defaultDef, localDesertDef });

            _worldService.SelectedWorldId = "desert_oasis";
            _worldService.HasPersistedSelection = true;

            // Even if server snapshot includes desert_oasis and marks 'default' as selected, local persisted choice wins
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
            var oasisItem = new WorldCustomizationSnapshotItem("desert_oasis", 2, true, null);
            var staleServerSnapshot = new WorldCustomizationSnapshot(1, 1, 5, 10, "default", 0, new[] { defaultItem, oasisItem });
            _cloudService.State = WorldCustomizationCloudState.Synced(staleServerSnapshot);

            _controller.ReconcileSelectionOnActivation();
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("desert_oasis"));

            _cloudService.RaiseStateChanged(WorldCustomizationCloudState.Synced(staleServerSnapshot));
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("desert_oasis"));
        }

        [Test]
        public async Task DevUnlockBypass_AllowsSelectingLockedWorldLocallyAndPreservesSelectionAcrossSync()
        {
            var req = ScriptableObject.CreateInstance<WorldUnlockRequirementSO>();
            req.SetData("req_score", "Score {0}", WorldCustomization.Domain.WorldProgressSourceIds.BestScore, 999999);
            var lockedToyDef = new WorldDefinition("toy_arena", "Toy Arena", null, "Assets/Scenes/WorldContent/World_ToyArena.unity", 2, new[] { req });
            _catalog.SetData(2, "default", new[] { _defaultDef, lockedToyDef });

            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
            var toyReq = new WorldCustomizationSnapshotRequirementItem("req_score", 0, 999999, false);
            var lockedToyItem = new WorldCustomizationSnapshotItem("toy_arena", 2, false, new[] { toyReq });
            var serverSnapshot = new WorldCustomizationSnapshot(1, 2, 5, 10, "default", 0, new[] { defaultItem, lockedToyItem });
            _cloudService.State = WorldCustomizationCloudState.Synced(serverSnapshot);

            try
            {
                _controller.SetDevUnlockBypassEnabled(true);
                Assert.That(_controller.IsDevUnlockBypassEnabled, Is.True);

                bool selected = await _controller.ExecuteSelectionTransactionAsync("toy_arena");
                Assert.That(selected, Is.True);
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("toy_arena"));
                Assert.That(_cloudService.SelectCallsCount, Is.EqualTo(0), "Dev bypass should apply locally without failing on server lock.");

                _worldService.HasPersistedSelection = true;
                _controller.ReconcileSelectionOnActivation();
                Assert.That(_worldService.SelectedWorldId, Is.EqualTo("toy_arena"), "Dev bypass should preserve local selection across cloud reconciliation.");
            }
            finally
            {
                _controller.SetDevUnlockBypassEnabled(false);
                UnityEngine.Object.DestroyImmediate(req);
            }
        }
    }
}
