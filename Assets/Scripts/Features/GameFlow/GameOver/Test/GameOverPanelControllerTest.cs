using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.Ads;
using BlockBlast.Features.GameFlow.Navigation;
using BlockBlast.Features.PlayerSession;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.GameOver.Test
{
    [TestFixture]
    public class GameOverPanelControllerTest
    {
        private GameObject _holderGo;
        private GameOverPanelView _view;
        private GameOverPanelController _controller;
        private GameObject _overlayGo;
        private GameObject _tryAgainGo;
        private GameObject _homeGo;
        private GameObject _reviveGo;
        private Button _tryAgainBtn;
        private Button _homeBtn;
        private Button _reviveBtn;

        private FakeSpawnService _spawnService;
        private FakeNavigator _navigator;
        private FakeAdService _adService;
        private FakeFinalizationService _finalizationService;

        [SetUp]
        public void SetUp()
        {
            _holderGo = new GameObject("GameOverHolder");
            _view = _holderGo.AddComponent<GameOverPanelView>();
            _controller = _holderGo.AddComponent<GameOverPanelController>();

            _overlayGo = new GameObject("OverlayRoot");
            _overlayGo.SetActive(false);

            _tryAgainGo = new GameObject("Button_TryAgain", typeof(Button));
            _tryAgainBtn = _tryAgainGo.GetComponent<Button>();

            _homeGo = new GameObject("Button_Home", typeof(Button));
            _homeBtn = _homeGo.GetComponent<Button>();

            _reviveGo = new GameObject("Button_Revive", typeof(Button));
            _reviveBtn = _reviveGo.GetComponent<Button>();

            _view.ConfigureForTest(_overlayGo, _tryAgainBtn, _homeBtn, _reviveBtn);

            _spawnService = new FakeSpawnService();
            _navigator = new FakeNavigator();
            _adService = new FakeAdService();
            _finalizationService = new FakeFinalizationService();

            _controller.InitializeForTest(_view, _spawnService, _navigator, _adService, _finalizationService);
        }

        [TearDown]
        public void TearDown()
        {
            if (_holderGo != null) UnityEngine.Object.DestroyImmediate(_holderGo);
            if (_overlayGo != null) UnityEngine.Object.DestroyImmediate(_overlayGo);
            if (_tryAgainGo != null) UnityEngine.Object.DestroyImmediate(_tryAgainGo);
            if (_homeGo != null) UnityEngine.Object.DestroyImmediate(_homeGo);
            if (_reviveGo != null) UnityEngine.Object.DestroyImmediate(_reviveGo);
        }

        [Test]
        public void OnNoMovesLeft_ShowsGameOverPanelView()
        {
            Assert.IsFalse(_view.IsVisible);

            _spawnService.TriggerGameOver();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsTrue(_tryAgainBtn.interactable);
            Assert.IsTrue(_homeBtn.interactable);
            Assert.IsTrue(_reviveBtn.gameObject.activeSelf);
        }

        [Test]
        public void TryAgain_CallsReloadPlayAsync_AndFinalizesSession()
        {
            _spawnService.TriggerGameOver();
            _controller.HandleTryAgainRequested();

            Assert.AreEqual(1, _finalizationService.FinalizeCalls);
            Assert.AreEqual(1, _navigator.ReloadPlayCalls);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _navigator.LastReloadPresentation);
        }

        [Test]
        public void Home_CallsLoadAsyncLobby_AndFinalizesSession()
        {
            _spawnService.TriggerGameOver();
            _controller.HandleHomeRequested();

            Assert.AreEqual(1, _finalizationService.FinalizeCalls);
            Assert.AreEqual(1, _navigator.LoadCalls);
            Assert.AreEqual(GameSceneRoute.Lobby, _navigator.LastRoute);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _navigator.LastPresentation);
        }

        [Test]
        public void TransitionInProgress_IgnoresFurtherActionClicks()
        {
            _spawnService.TriggerGameOver();
            _navigator.IsTransitioning = true;

            _controller.HandleTryAgainRequested();
            _controller.HandleHomeRequested();

            Assert.AreEqual(0, _navigator.ReloadPlayCalls);
            Assert.AreEqual(0, _navigator.LoadCalls);
        }

        [Test]
        public void ReviveRequested_RewardGranted_ReplacesTray_CancelsFinalization_HidesPanel()
        {
            _spawnService.TriggerGameOver();
            _adService.ShouldRewardRevive = true;

            _controller.HandleReviveRequested();

            Assert.AreEqual(1, _spawnService.ReviveCallCount);
            Assert.AreEqual(1, _finalizationService.CancelCalls);
            Assert.IsFalse(_view.IsVisible);
        }

        [Test]
        public void ReviveRequested_AdFailsOrUnavailable_LeavesPanelVisibleAndDisablesRevive()
        {
            _spawnService.TriggerGameOver();
            _adService.ShouldRewardRevive = false;

            _controller.HandleReviveRequested();

            Assert.AreEqual(0, _spawnService.ReviveCallCount);
            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_reviveBtn.gameObject.activeSelf);
        }

        [Test]
        public void SecondGameOver_ReviveNotOffered()
        {
            _spawnService.TriggerGameOver();
            _adService.ShouldRewardRevive = true;
            _controller.HandleReviveRequested();

            // Ad policy now marks revive used
            _adService.CanOfferRevive = false;

            // Second game over
            _spawnService.TriggerGameOver();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_reviveBtn.gameObject.activeSelf);
        }

        [Test]
        public void TryAgain_TriggersInterstitial_ThenProceedsToReload()
        {
            _spawnService.TriggerGameOver();
            _adService.InterstitialShowsImmediately = true;

            _controller.HandleTryAgainRequested();

            Assert.AreEqual(1, _adService.InterstitialCallCount);
            Assert.AreEqual(1, _navigator.ReloadPlayCalls);
        }

        private sealed class FakeSpawnService : ISpawnService
        {
            public event Action OnNoMovesLeft;
            public event Action<BlockModel[], Vector3[]> OnBatchSpawned { add { } remove { } }

            public int ReviveCallCount { get; private set; }

            public void TriggerGameOver() => OnNoMovesLeft?.Invoke();
            public void SpawnBatch(int score) { }
            public void MarkSlotEmpty(int slotIndex) { }
            public bool TryReviveWithPlayableBatch()
            {
                ReviveCallCount++;
                return true;
            }
        }

        private sealed class FakeFinalizationService : IGameSessionFinalizationService
        {
            public bool IsFinalized { get; private set; }
            public bool IsPendingFinalization { get; private set; }
            public int FinalizeCalls { get; private set; }
            public int CancelCalls { get; private set; }

            public void FinalizeCurrentRun()
            {
                FinalizeCalls++;
                IsFinalized = true;
                IsPendingFinalization = false;
            }

            public void CancelPendingFinalization()
            {
                CancelCalls++;
                IsPendingFinalization = false;
            }
        }

        private sealed class FakeAdService : IAdService
        {
            public bool IsRewardedReviveReady => true;
            public bool CanOfferRevive { get; set; } = true;
            public GameOverAdPolicy AdPolicy => null;

            public bool ShouldRewardRevive { get; set; } = true;
            public bool InterstitialShowsImmediately { get; set; } = true;
            public int InterstitialCallCount { get; private set; }

            public void SetPlayBannerRequested(bool requested) { }

            public bool TryShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
            {
                if (ShouldRewardRevive)
                {
                    onRewardGranted?.Invoke();
                    return true;
                }
                onUnavailableOrFailed?.Invoke();
                return false;
            }

            public bool TryShowGameOverInterstitial(Action onClosedOrUnavailable)
            {
                InterstitialCallCount++;
                if (InterstitialShowsImmediately)
                {
                    onClosedOrUnavailable?.Invoke();
                }
                return true;
            }

            public void ResetRunState() { }
        }

        private sealed class FakeNavigator : IGameSceneNavigator
        {
            public bool IsTransitioning { get; set; }
            public int LoadCalls { get; private set; }
            public int ReloadPlayCalls { get; private set; }
            public GameSceneRoute LastRoute { get; private set; }
            public SceneTransitionPresentation LastPresentation { get; private set; }
            public SceneTransitionPresentation LastReloadPresentation { get; private set; }

            public Task LoadAsync(
                GameSceneRoute route,
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                LoadCalls++;
                LastRoute = route;
                LastPresentation = presentation;
                return Task.CompletedTask;
            }

            public Task ReloadPlayAsync(
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                ReloadPlayCalls++;
                LastReloadPresentation = presentation;
                return Task.CompletedTask;
            }
        }
    }
}
