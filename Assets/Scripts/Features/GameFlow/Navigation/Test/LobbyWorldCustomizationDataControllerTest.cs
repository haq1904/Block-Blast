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
            public WorldCatalogSO Catalog => null;
            public IReadOnlyList<IWorldEnvironmentHost> RegisteredHosts => Array.Empty<IWorldEnvironmentHost>();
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
                definition = new WorldDefinition(worldId, worldId, null, null, null, null);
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
        private WorldCustomizationCatalogSO _catalog;
        private WorldCustomizationDefinitionSO _defaultDef;
        private WorldCustomizationDefinitionSO _desertDef;

        [SetUp]
        public void SetUp()
        {
            _holder = new GameObject("ControllerHolder");
            _holder.AddComponent<CanvasGroup>();
            _view = _holder.AddComponent<LobbyWorldCustomizationOverlayView>();
            _controller = _holder.AddComponent<LobbyWorldCustomizationDataController>();

            _defaultDef = ScriptableObject.CreateInstance<WorldCustomizationDefinitionSO>();
            _defaultDef.SetData("default", "Default", null, true, 1, null);

            _desertDef = ScriptableObject.CreateInstance<WorldCustomizationDefinitionSO>();
            _desertDef.SetData("world_desert", "Desert", null, true, 1, null);

            _catalog = ScriptableObject.CreateInstance<WorldCustomizationCatalogSO>();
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
            UnityEngine.Object.DestroyImmediate(_holder);
            UnityEngine.Object.DestroyImmediate(_catalog);
            UnityEngine.Object.DestroyImmediate(_defaultDef);
            UnityEngine.Object.DestroyImmediate(_desertDef);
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
    }
}
