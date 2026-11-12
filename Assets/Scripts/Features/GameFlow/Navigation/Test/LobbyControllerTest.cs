using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Camera;
using BlockBlast.Features.GameFlow.Navigation;
using BlockBlast.Features.GameFlow.Play;
using BlockBlast.Features.GameFlow.State;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.Lobby.GameCenter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public partial class LobbyControllerTest
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private GameObject _controllerObj;
        private LobbyController _controller;
        private LobbyUiRouterView _uiRouter;
        private LobbyWorldCustomizationOverlayView _customOverlay;
        private LobbyGameCenterPanelView _gameCenterPanel;
        private LobbySettingsOverlayView _settingsOverlay;
        private LobbyWorldButtonView _btnPlay;
        private LobbyWorldButtonView _btnCustom;
        private LobbyWorldButtonView _btnGameCenter;
        private LobbyWorldButtonView _btnSettings;
        private FakeCameraService _fakeCamera;
        private FakeNavigator _fakeNavigator;
        private FakeTransitionVfxService _fakeTransitionVfx;
        private FakeGameFlowStateService _fakeFlowService;
        private int _lobbyLayer;

        private LobbyWorldButtonView CreateButton(string name, LobbyWorldButtonAction action, bool addCollider = true, bool correctLayer = true)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            if (correctLayer)
            {
                go.layer = _lobbyLayer != -1 ? _lobbyLayer : 8;
            }
            Collider col = null;
            if (addCollider)
            {
                col = go.AddComponent<BoxCollider>();
            }
            var view = go.AddComponent<LobbyWorldButtonView>();
            view.Action = action;
            view.HitCollider = col;
            return view;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
            _createdObjects.Clear();

            _fakeCamera = new FakeCameraService();
            _fakeNavigator = new FakeNavigator();
            _fakeTransitionVfx = new FakeTransitionVfxService();
            _fakeFlowService = new FakeGameFlowStateService { CurrentState = GameFlowStateId.Lobby };

            ServiceLocator.Register<IWorldCameraTransitionService>(_fakeCamera);
            ServiceLocator.Register<IGameSceneNavigator>(_fakeNavigator);
            ServiceLocator.Register<IWorldPlayTransitionVfxService>(_fakeTransitionVfx);
            ServiceLocator.Register<IGameFlowStateService>(_fakeFlowService);

            _lobbyLayer = LayerMask.NameToLayer("LobbyInteractable");
            if (_lobbyLayer == -1) _lobbyLayer = 8;

            _btnPlay = CreateButton("TestBtnPlay", LobbyWorldButtonAction.Play);
            _btnCustom = CreateButton("TestBtnCustom", LobbyWorldButtonAction.Customization);
            _btnGameCenter = CreateButton("TestBtnGameCenter", LobbyWorldButtonAction.GameCenter);
            _btnSettings = CreateButton("TestBtnSettings", LobbyWorldButtonAction.Settings);

            _controllerObj = new GameObject("TestLobbyController");
            _createdObjects.Add(_controllerObj);

            var customObj = new GameObject("TestCustomOverlay");
            _createdObjects.Add(customObj);
            customObj.AddComponent<CanvasGroup>();
            _customOverlay = customObj.AddComponent<LobbyWorldCustomizationOverlayView>();

            var gameCenterObj = new GameObject("TestGameCenterPanel");
            _createdObjects.Add(gameCenterObj);
            gameCenterObj.AddComponent<CanvasGroup>();
            _gameCenterPanel = gameCenterObj.AddComponent<LobbyGameCenterPanelView>();

            var settingsObj = new GameObject("TestSettingsOverlay");
            _createdObjects.Add(settingsObj);
            settingsObj.AddComponent<CanvasGroup>();
            _settingsOverlay = settingsObj.AddComponent<LobbySettingsOverlayView>();

            _uiRouter = _controllerObj.AddComponent<LobbyUiRouterView>();
            _uiRouter.SetReferencesForTest(_customOverlay, _gameCenterPanel, _settingsOverlay);

            _controller = _controllerObj.AddComponent<LobbyController>();
            _controller.UiRouter = _uiRouter;
            _controller.WorldButtons = new[] { _btnPlay, _btnCustom, _btnGameCenter, _btnSettings };

            var awake = typeof(LobbyController).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            awake?.Invoke(_controller, null);
            onEnable?.Invoke(_controller, null);
        }

        [TearDown]
        public void TearDown()
        {
            DG.Tweening.DOTween.KillAll();
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            ServiceLocator.ClearAll();
        }

        [Test]
        public void EventLifecycle_DisableThenEnable_PreservesSingleBinding()
        {
            int clickCount = 0;
            _fakeCamera.OnMoveToPlay = () => clickCount++;

            var onDisable = typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            // Disable then re-enable controller
            onDisable?.Invoke(_controller, null);
            onEnable?.Invoke(_controller, null);

            // Trigger button click
            _btnPlay.OnPointerClick(null);

            Assert.AreEqual(1, clickCount, "Click handler must be invoked exactly once after disable/enable cycle.");
        }

        [Test]
        public async Task RequestPlayAsync_DoubleClick_OnlyTriggersOneNavigationRequest()
        {
            var tcs = new TaskCompletionSource<bool>();
            _fakeNavigator.LoadOverride = tcs.Task;

            var task1 = _controller.RequestPlayAsync();
            var task2 = _controller.RequestPlayAsync();

            tcs.SetResult(true);
            await Task.WhenAll(task1, task2);

            Assert.AreEqual(1, _fakeNavigator.LoadCount, "Double click must only trigger a single LoadAsync request.");
        }

        [Test]
        public async Task RequestPlayAsync_CameraCompletesBeforeNavigatorLoad()
        {
            var executionOrder = new List<string>();

            _fakeCamera.OnMoveToPlay = () => executionOrder.Add("CameraCompleted");
            _fakeNavigator.OnLoad = () => executionOrder.Add("NavigatorStarted");

            await _controller.RequestPlayAsync();

            Assert.AreEqual(2, executionOrder.Count);
            Assert.AreEqual("CameraCompleted", executionOrder[0]);
            Assert.AreEqual("NavigatorStarted", executionOrder[1]);
        }

        [Test]
        public async Task RequestPlayAsync_WaitsForFogCoverAndCameraBeforeNavigatorLoad()
        {
            var coverCompletion = new TaskCompletionSource<bool>();
            var cameraCompletion = new TaskCompletionSource<bool>();
            _fakeTransitionVfx.CoverOverride = coverCompletion.Task;
            _fakeCamera.MoveToPlayOverride = cameraCompletion.Task;

            Task request = _controller.RequestPlayAsync();

            Assert.AreEqual(1, _fakeTransitionVfx.CoverCallCount);
            Assert.AreEqual(1, _fakeCamera.MoveToPlayCallCount);
            Assert.AreEqual(0, _fakeNavigator.LoadCount);

            cameraCompletion.SetResult(true);
            await Task.Yield();
            Assert.AreEqual(0, _fakeNavigator.LoadCount, "Navigator must wait for fog cover.");

            coverCompletion.SetResult(true);
            await request;

            Assert.AreEqual(1, _fakeNavigator.LoadCount);
        }

        [Test]
        public async Task RequestPlayAsync_WhenFogCoverFails_ResetsFogAndDoesNotNavigate()
        {
            _fakeTransitionVfx.ThrowOnCover = new InvalidOperationException("Fog cover failed");
            LogAssert.Expect(LogType.Warning, new Regex("Play transition failed"));

            await _controller.RequestPlayAsync();

            Assert.AreEqual(1, _fakeTransitionVfx.ResetCallCount);
            Assert.IsTrue(_fakeCamera.SnapToLobbyCalled);
            Assert.AreEqual(0, _fakeNavigator.LoadCount);
        }

        [Test]
        public async Task RequestPlayAsync_UsesPlayRouteWithoutLoadingScreen()
        {
            await _controller.RequestPlayAsync();

            Assert.AreEqual(GameSceneRoute.Play, _fakeNavigator.LastRoute);
            Assert.AreEqual(SceneTransitionPresentation.None, _fakeNavigator.LastPresentation);
            Assert.AreEqual(0f, _fakeNavigator.LastMinimumVisibleDuration, 0.0001f);
        }

        [Test]
        public async Task RequestPlayAsync_LocksInputAndStartsFogAndCameraImmediately()
        {
            var coverCompletion = new TaskCompletionSource<bool>();
            var cameraCompletion = new TaskCompletionSource<bool>();
            _fakeTransitionVfx.CoverOverride = coverCompletion.Task;
            _fakeCamera.MoveToPlayOverride = cameraCompletion.Task;

            Task request = _controller.RequestPlayAsync();

            Assert.IsFalse(_btnPlay.IsInteractable, "World input must be disabled immediately.");
            Assert.AreEqual(1, _fakeTransitionVfx.CoverCallCount, "Fog cover must start immediately.");
            Assert.AreEqual(1, _fakeCamera.MoveToPlayCallCount, "Camera move must start immediately.");
            Assert.AreEqual(0, _fakeNavigator.LoadCount, "Navigator must wait for transitions to complete.");

            coverCompletion.SetResult(true);
            cameraCompletion.SetResult(true);
            await request;

            Assert.AreEqual(1, _fakeNavigator.LoadCount);
        }

        [Test]
        public async Task RequestPlayAsync_WhenCameraFails_SnapsCameraToLobbyAndRestoresInput()
        {
            _fakeCamera.ThrowOnMoveToPlay = new InvalidOperationException("Camera tween exploded");

            await _controller.RequestPlayAsync();

            Assert.IsTrue(_fakeCamera.SnapToLobbyCalled, "Camera must snap back to Lobby on failure.");
            Assert.IsTrue(_btnPlay.IsInteractable, "Buttons must be restored to interactable on camera failure.");
            Assert.AreEqual(0, _fakeNavigator.LoadCount, "Navigator must not be called when camera fails.");
        }

        [Test]
        public async Task RequestPlayAsync_WhenNavigatorFails_MovesCameraBackToLobbyAndRestoresInput()
        {
            _fakeNavigator.ThrowOnLoad = new InvalidOperationException("Scene transition failed");
            LogAssert.Expect(LogType.Exception, new Regex("Scene transition failed"));

            await _controller.RequestPlayAsync();

            Assert.IsTrue(_fakeCamera.MoveToLobbyCalled, "Camera must move back to Lobby when navigation fails.");
            Assert.IsTrue(_btnPlay.IsInteractable, "Buttons must be restored to interactable on navigation failure.");
        }

        [Test]
        public void ValidateWorldButtons_WhenValid_ReturnsTrue()
        {
            Assert.IsTrue(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenCountNotFour_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("must contain exactly 4"));
            _controller.WorldButtons = new[] { _btnPlay, _btnCustom };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenNullEntry_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("World button at index 1 is null"));
            _controller.WorldButtons = new[] { _btnPlay, null, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenDuplicateView_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("Duplicate button view reference"));
            _controller.WorldButtons = new[] { _btnPlay, _btnPlay, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenDuplicateAction_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("Duplicate action"));
            var dupPlay = CreateButton("DupPlay", LobbyWorldButtonAction.Play);
            _controller.WorldButtons = new[] { _btnPlay, dupPlay, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenMissingAction_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("must contain actions: Play, Customization, GameCenter, and Settings"));
            var unknownActionBtn = CreateButton("UnknownAction", (LobbyWorldButtonAction)99);
            _controller.WorldButtons = new[] { _btnPlay, _btnCustom, _btnGameCenter, unknownActionBtn };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenColliderMissing_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("missing a Collider"));
            var noCol = CreateButton("NoCol", LobbyWorldButtonAction.Play, addCollider: false);
            _controller.WorldButtons = new[] { noCol, _btnCustom, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenColliderBelongsToDifferentObject_ReturnsFalseAndLogsError()
        {
            LogAssert.Expect(LogType.Error, new Regex("belongs to another GameObject"));
            var otherObj = new GameObject("OtherObj");
            _createdObjects.Add(otherObj);
            var otherCol = otherObj.AddComponent<BoxCollider>();
            var badButton = CreateButton("BadColButton", LobbyWorldButtonAction.Play, addCollider: false);
            badButton.HitCollider = otherCol;
            _controller.WorldButtons = new[] { badButton, _btnCustom, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenWrongLayer_ReturnsFalseAndLogsError()
        {
            var wrongLayerBtn = CreateButton("WrongLayerBtn", LobbyWorldButtonAction.Play, correctLayer: false);
            wrongLayerBtn.gameObject.layer = 0; // Default layer
            LogAssert.Expect(LogType.Error, new Regex("expected 'LobbyInteractable'"));
            _controller.WorldButtons = new[] { wrongLayerBtn, _btnCustom, _btnGameCenter, _btnSettings };
            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void ValidateWorldButtons_WhenColliderDisabled_ReturnsFalseAndLogsError()
        {
            _btnPlay.HitCollider.enabled = false;
            LogAssert.Expect(LogType.Error, new Regex("collider is disabled"));

            Assert.IsFalse(_controller.ValidateWorldButtons());
        }

        [Test]
        public void OnEnable_WhenInitialColliderDisabled_DoesNotBindUntilFixed()
        {
            var onDisable = typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            onDisable?.Invoke(_controller, null);
            typeof(LobbyController).GetField("_hasBoundValidButtons", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(_controller, false);
            _btnPlay.HitCollider.enabled = false;
            LogAssert.Expect(LogType.Error, new Regex("collider is disabled"));
            onEnable?.Invoke(_controller, null);

            _btnPlay.HitCollider.enabled = true;
            int clickCount = 0;
            _fakeCamera.OnMoveToPlay = () => clickCount++;
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(0, clickCount);

            onDisable?.Invoke(_controller, null);
            onEnable?.Invoke(_controller, null);
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(1, clickCount);
        }

        [Test]
        public void OnEnable_WhenPreviouslyBoundColliderTemporarilyDisabled_AllowsRecovery()
        {
            var onDisable = typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            onDisable?.Invoke(_controller, null);
            _btnPlay.HitCollider.enabled = false;
            onEnable?.Invoke(_controller, null);

            int clickCount = 0;
            _fakeCamera.OnMoveToPlay = () => clickCount++;
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(0, clickCount);

            _btnPlay.HitCollider.enabled = true;
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(1, clickCount);
        }

        [Test]
        public void OnEnable_WhenValidationFails_AbortsBindingAndDoesNotTriggerClick()
        {
            var onDisable = typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            onDisable?.Invoke(_controller, null);

            // Assign invalid configuration
            _controller.WorldButtons = new[] { _btnPlay };
            LogAssert.Expect(LogType.Error, new Regex("must contain exactly 4"));

            onEnable?.Invoke(_controller, null);

            int clickCount = 0;
            _fakeCamera.OnMoveToPlay = () => clickCount++;

            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(0, clickCount, "Click must not trigger transition when OnEnable validation failed.");

            // Restore valid configuration and re-enable
            onDisable?.Invoke(_controller, null);
            _controller.WorldButtons = new[] { _btnPlay, _btnCustom, _btnGameCenter, _btnSettings };
            onEnable?.Invoke(_controller, null);

            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(1, clickCount, "Click must trigger transition once re-enabled with valid configuration.");
        }

        [Test]
        public void WorldButton_Customization_OpensOverlayAndDisablesWorldButtons()
        {
            _btnCustom.OnPointerClick(null);
            Assert.IsTrue(_customOverlay.gameObject.activeSelf, "Customization overlay must be activated.");
            Assert.IsFalse(_gameCenterPanel.gameObject.activeSelf, "GameCenter panel must be hidden.");
            Assert.IsFalse(_settingsOverlay.gameObject.activeSelf, "Settings overlay must be hidden.");
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsFalse(_controller.WorldButtons[i].HitCollider.enabled, $"Button {i} should be disabled when Customization overlay is open.");
            }
        }

        [Test]
        public void WorldButton_GameCenter_OpensGameCenterPanelAndDisablesWorldButtons()
        {
            _btnGameCenter.OnPointerClick(null);
            Assert.IsTrue(_gameCenterPanel.gameObject.activeSelf, "GameCenter panel must be activated.");
            Assert.IsFalse(_customOverlay.gameObject.activeSelf, "Customization overlay must be hidden.");
            Assert.IsFalse(_settingsOverlay.gameObject.activeSelf, "Settings overlay must be hidden.");
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsFalse(_controller.WorldButtons[i].HitCollider.enabled, $"Button {i} should be disabled when GameCenter panel is open.");
            }
        }

        [Test]
        public void WorldButton_Settings_OpensSettingsOverlayAndDisablesWorldButtons()
        {
            _btnSettings.OnPointerClick(null);
            Assert.IsTrue(_settingsOverlay.gameObject.activeSelf, "Settings overlay must be activated.");
            Assert.IsFalse(_customOverlay.gameObject.activeSelf, "Customization overlay must be hidden.");
            Assert.IsFalse(_gameCenterPanel.gameObject.activeSelf, "GameCenter panel must be hidden.");
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsFalse(_controller.WorldButtons[i].HitCollider.enabled, $"Button {i} should be disabled when Settings overlay is open.");
            }
        }

        [Test]
        public void OpenCustomization_WhenRouterMissingOrUnconfigured_LogsErrorAndDoesNotDisableButtons()
        {
            _controller.UiRouter = null;
            LogAssert.Expect(LogType.Error, new Regex("Cannot open Customization: LobbyUiRouterView is not configured."));
            _controller.OpenCustomization();
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsTrue(_controller.WorldButtons[i].HitCollider.enabled);
            }
        }

        [Test]
        public void LobbyWorldButtonView_WhenColliderMissing_IsInteractableIsFalse()
        {
            var btn = CreateButton("BtnNoCol", LobbyWorldButtonAction.Play, addCollider: false);
            Assert.IsFalse(btn.IsInteractable);

            LogAssert.Expect(LogType.Error, new Regex("Missing Collider on BtnNoCol"));
            btn.OnPointerClick(null);
        }

        [Test]
        public void LobbyWorldButtonView_WhenColliderDisabled_IsInteractableIsFalse()
        {
            _btnPlay.HitCollider.enabled = false;
            Assert.IsFalse(_btnPlay.IsInteractable);
        }

        [Test]
        public void LobbyWorldButtonView_WhenColliderBelongsToDifferentObject_IsInteractableIsFalse()
        {
            var otherObj = new GameObject("OtherObj");
            _createdObjects.Add(otherObj);
            var otherCol = otherObj.AddComponent<BoxCollider>();

            _btnPlay.HitCollider = otherCol;
            Assert.IsFalse(_btnPlay.IsInteractable);

            _btnPlay.SetInteractable(false);
            Assert.IsTrue(otherCol.enabled, "A button must not toggle a Collider owned by another GameObject.");

            LogAssert.Expect(LogType.Error, new Regex("belongs to another GameObject"));
            _btnPlay.OnPointerClick(null);
        }

        [Test]
        public void OnEnable_WhenNavigatorTransitioning_LocksAllWorldButtonsAndIgnoresClicks()
        {
            InvokeOnDisable();
            _fakeFlowService.IsTransitioning = true;
            _fakeNavigator.IsTransitioning = true;
            InvokeOnEnable();

            Assert.IsFalse(_btnPlay.IsInteractable);
            Assert.IsFalse(_btnCustom.IsInteractable);
            Assert.IsFalse(_btnGameCenter.IsInteractable);
            Assert.IsFalse(_btnSettings.IsInteractable);
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(0, _fakeCamera.MoveToPlayCallCount);
            Assert.AreEqual(0, _fakeNavigator.LoadCount);
        }

        [Test]
        public async Task OnEnable_WhenTransitionFinishes_UnlocksButtonsAndProcessesFirstClick()
        {
            InvokeOnDisable();
            _fakeFlowService.IsTransitioning = true;
            _fakeNavigator.IsTransitioning = true;
            InvokeOnEnable();

            Assert.IsFalse(_btnPlay.IsInteractable);
            _fakeFlowService.IsTransitioning = false;
            _fakeNavigator.IsTransitioning = false;
            await Task.Yield();

            Assert.IsTrue(_btnPlay.IsInteractable);
            Assert.IsTrue(_btnCustom.IsInteractable);
            Assert.IsTrue(_btnGameCenter.IsInteractable);
            Assert.IsTrue(_btnSettings.IsInteractable);
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(1, _fakeCamera.MoveToPlayCallCount);
        }

        [Test]
        public async Task OnDisable_WhileWaitingForTransition_CancelsGateAndRestoresCanonicalState()
        {
            InvokeOnDisable();
            _fakeFlowService.IsTransitioning = true;
            _fakeNavigator.IsTransitioning = true;
            InvokeOnEnable();
            Assert.IsFalse(_btnPlay.IsInteractable);

            InvokeOnDisable();
            Assert.IsTrue(_btnPlay.IsInteractable, "Disabling controller must restore canonical collider state.");

            _fakeFlowService.IsTransitioning = false;
            _fakeNavigator.IsTransitioning = false;
            await Task.Yield();

            int clickCount = 0;
            _fakeCamera.OnMoveToPlay = () => clickCount++;
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(0, clickCount, "Buttons must not be bound after controller was disabled.");
        }

        [Test]
        public void OnEnable_WhenNavigatorIdle_WorldButtonsRemainInteractableImmediately()
        {
            InvokeOnDisable();
            _fakeFlowService.IsTransitioning = false;
            _fakeNavigator.IsTransitioning = false;
            InvokeOnEnable();

            Assert.IsTrue(_btnPlay.IsInteractable);
            Assert.IsTrue(_btnCustom.IsInteractable);
            Assert.IsTrue(_btnGameCenter.IsInteractable);
            Assert.IsTrue(_btnSettings.IsInteractable);
            _btnPlay.OnPointerClick(null);
            Assert.AreEqual(1, _fakeCamera.MoveToPlayCallCount);
        }

        [Test]
        public void WorldButton_Play_SendsStartPlayIntentAndInvokesParticipant()
        {
            _btnPlay.OnPointerClick(null);

            Assert.Contains(GameFlowIntent.StartPlay, _fakeFlowService.ReceivedIntents);
            Assert.AreEqual(1, _fakeCamera.MoveToPlayCallCount);
        }

        [Test]
        public async Task Participant_RestoreLobbyAfterFailure_SnapsCameraAndRestoresInput()
        {
            var participant = (ILobbyPlayTransitionParticipant)_controller;
            Assert.IsNotNull(participant);

            await participant.RestoreLobbyAfterFailureAsync(CancellationToken.None);

            Assert.IsTrue(_fakeCamera.SnapToLobbyCalled);
            Assert.IsTrue(_btnPlay.IsInteractable);
        }

        private void InvokeOnDisable() => typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(_controller, null);
        private void InvokeOnEnable() => typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(_controller, null);

        // --- Fakes ---

        private sealed class FakeCameraService : IWorldCameraTransitionService
        {
            public bool IsMoving { get; set; }
            public bool SnapToLobbyCalled { get; private set; }
            public bool MoveToLobbyCalled { get; private set; }
            public int MoveToPlayCallCount { get; private set; }
            public Action OnMoveToPlay { get; set; }
            public Exception ThrowOnMoveToPlay { get; set; }
            public Task MoveToPlayOverride { get; set; }

            public Task MoveToPlayAsync(CancellationToken cancellationToken = default)
            {
                if (ThrowOnMoveToPlay != null) throw ThrowOnMoveToPlay;
                MoveToPlayCallCount++;
                OnMoveToPlay?.Invoke();
                return MoveToPlayOverride ?? Task.CompletedTask;
            }

            public Task MoveToLobbyAsync(CancellationToken cancellationToken = default)
            {
                MoveToLobbyCalled = true;
                return Task.CompletedTask;
            }

            public void SnapToLobby()
            {
                SnapToLobbyCalled = true;
            }
        }

        private sealed class FakeTransitionVfxService : IWorldPlayTransitionVfxService
        {
            public bool IsReady { get; set; } = true;
            public bool IsCovered { get; set; }
            public int CoverCallCount { get; private set; }
            public int RevealCallCount { get; private set; }
            public int ResetCallCount { get; private set; }
            public Task CoverOverride { get; set; }
            public Task RevealOverride { get; set; }
            public Exception ThrowOnCover { get; set; }

            public Task CoverTableAsync(CancellationToken cancellationToken = default)
            {
                CoverCallCount++;
                if (ThrowOnCover != null) throw ThrowOnCover;
                IsCovered = true;
                return CoverOverride ?? Task.CompletedTask;
            }

            public Task RevealTableAsync(CancellationToken cancellationToken = default)
            {
                RevealCallCount++;
                IsCovered = false;
                return RevealOverride ?? Task.CompletedTask;
            }

            public void ResetImmediate()
            {
                ResetCallCount++;
                IsCovered = false;
            }
        }

        private sealed class FakeNavigator : IGameSceneNavigator
        {
            public bool IsTransitioning { get; set; }
            public int LoadCount { get; private set; }
            public Action OnLoad { get; set; }
            public Task LoadOverride { get; set; }
            public Exception ThrowOnLoad { get; set; }
            public GameSceneRoute LastRoute { get; private set; }
            public SceneTransitionPresentation LastPresentation { get; private set; }
            public float LastMinimumVisibleDuration { get; private set; }

            public async Task LoadAsync(
                GameSceneRoute route,
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastRoute = route;
                LastPresentation = presentation;
                LastMinimumVisibleDuration = minimumVisibleDuration;
                OnLoad?.Invoke();
                if (ThrowOnLoad != null) throw ThrowOnLoad;
                if (LoadOverride != null) await LoadOverride;
            }

            public Task ReloadPlayAsync(
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }
    }
}
