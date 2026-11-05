using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.Ads;
using BlockBlast.Features.GameFlow.State;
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
        private FakeGameFlowStateService _flowService;
        private FakeAdService _adService;
        private FakeFinalizationService _finalizationService;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();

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
            _flowService = new FakeGameFlowStateService { CurrentState = GameFlowStateId.Playing };
            _adService = new FakeAdService();
            _finalizationService = new FakeFinalizationService();

            _controller.InitializeForTest(_view, _spawnService, _flowService, _adService, _finalizationService);
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.ClearAll();

            if (_holderGo != null) UnityEngine.Object.DestroyImmediate(_holderGo);
            if (_overlayGo != null) UnityEngine.Object.DestroyImmediate(_overlayGo);
            if (_tryAgainGo != null) UnityEngine.Object.DestroyImmediate(_tryAgainGo);
            if (_homeGo != null) UnityEngine.Object.DestroyImmediate(_homeGo);
            if (_reviveGo != null) UnityEngine.Object.DestroyImmediate(_reviveGo);
        }

        [Test]
        public void OnNoMovesLeft_ShowsGameOverPanelView_AndRequestsReportGameOver()
        {
            Assert.IsFalse(_view.IsVisible);

            _spawnService.TriggerGameOver();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsTrue(_tryAgainBtn.interactable);
            Assert.IsTrue(_homeBtn.interactable);
            Assert.IsTrue(_reviveBtn.gameObject.activeSelf);
            Assert.Contains(GameFlowIntent.ReportGameOver, _flowService.ReceivedIntents);
        }

        [Test]
        public void TryAgain_RequestsRestartPlay_AndFinalizesSession()
        {
            _spawnService.TriggerGameOver();
            _controller.HandleTryAgainRequested();

            Assert.AreEqual(1, _finalizationService.FinalizeCalls);
            Assert.AreEqual(1, _adService.RecordFinalizedRunCalls);
            Assert.Contains(GameFlowIntent.RestartPlay, _flowService.ReceivedIntents);
        }

        [Test]
        public void Home_RequestsReturnHome_AndFinalizesSession()
        {
            _spawnService.TriggerGameOver();
            _controller.HandleHomeRequested();

            Assert.AreEqual(1, _finalizationService.FinalizeCalls);
            Assert.AreEqual(1, _adService.RecordFinalizedRunCalls);
            Assert.Contains(GameFlowIntent.ReturnHome, _flowService.ReceivedIntents);
        }

        [Test]
        public void TryAgain_RetriedAfterFailure_OnlyFinalizesAndRecordsOnce()
        {
            _spawnService.TriggerGameOver();

            // Simulate flow rejection or retry:
            _controller.HandleTryAgainRequested();
            Assert.AreEqual(1, _finalizationService.FinalizeCalls);
            Assert.AreEqual(1, _adService.RecordFinalizedRunCalls);

            // Retry action click:
            _controller.HandleTryAgainRequested();
            Assert.AreEqual(1, _finalizationService.FinalizeCalls, "Already finalized run must not increment finalization");
            Assert.AreEqual(1, _adService.RecordFinalizedRunCalls, "Subsequent attempt must not double-count finalized run");
        }

        [Test]
        public void ReviveButton_HiddenWhenRewardedAdNotReady()
        {
            _adService.IsRewardedReviveReady = false;
            _spawnService.TriggerGameOver();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_reviveBtn.gameObject.activeSelf, "Revive CTA must be hidden when rewarded ad is not ready");
        }

        [Test]
        public void ReviveButton_ShownWhenRewardedAdIsReady()
        {
            _adService.IsRewardedReviveReady = true;
            _spawnService.TriggerGameOver();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsTrue(_reviveBtn.gameObject.activeSelf);
        }

        [Test]
        public void TransitionInProgress_IgnoresFurtherActionClicks()
        {
            _spawnService.TriggerGameOver();
            _flowService.IsTransitioning = true;
            _flowService.ReceivedIntents.Clear();

            _controller.HandleTryAgainRequested();
            _controller.HandleHomeRequested();

            Assert.AreEqual(0, _flowService.ReceivedIntents.Count);
        }

        [Test]
        public void ReviveRequested_RewardGranted_ReplacesTray_CancelsFinalization_HidesPanel()
        {
            _spawnService.TriggerGameOver();
            _adService.ShouldRewardRevive = true;

            _controller.HandleReviveRequested();

            Assert.AreEqual(1, _spawnService.ReviveCallCount);
            Assert.AreEqual(1, _finalizationService.CancelCalls);
            Assert.Contains(GameFlowIntent.ReviveSucceeded, _flowService.ReceivedIntents);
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

            Assert.IsFalse(_view.IsVisible);

            _spawnService.TriggerGameOver();
            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_reviveBtn.gameObject.activeSelf);
        }

        [Test]
        public void StateChanged_SynchronizesView()
        {
            _controller.Synchronize(GameFlowStateId.GameOver);
            Assert.IsTrue(_view.IsVisible);

            _controller.Synchronize(GameFlowStateId.Playing);
            Assert.IsFalse(_view.IsVisible);
        }

        [Test]
        public void LateRegisteredSpawnService_IsBoundOnUpdate_AndTriggersGameOverOnce()
        {
            ServiceLocator.ClearAll();

            var lateGo = new GameObject("LateJoinGameOverHolder");
            GameObject lateOverlay = null;
            GameObject lateTryAgainGo = null;
            GameObject lateHomeGo = null;
            GameObject lateReviveGo = null;

            try
            {
                var lateView = lateGo.AddComponent<GameOverPanelView>();
                lateOverlay = new GameObject("LateOverlay");
                lateOverlay.SetActive(false);
                lateTryAgainGo = new GameObject("LateBtn_TryAgain", typeof(Button));
                lateHomeGo = new GameObject("LateBtn_Home", typeof(Button));
                lateReviveGo = new GameObject("LateBtn_Revive", typeof(Button));

                var lateTryAgain = lateTryAgainGo.GetComponent<Button>();
                var lateHome = lateHomeGo.GetComponent<Button>();
                var lateRevive = lateReviveGo.GetComponent<Button>();
                lateView.ConfigureForTest(lateOverlay, lateTryAgain, lateHome, lateRevive);

                var lateController = lateGo.AddComponent<GameOverPanelController>();
                var lateFlow = new FakeGameFlowStateService { CurrentState = GameFlowStateId.Playing };
                lateController.InitializeForTest(lateView, null, lateFlow, _adService, _finalizationService);

                var lateSpawn = new FakeSpawnService();

                // Trigger before registration & update: controller should not receive the event
                lateSpawn.TriggerGameOver();
                Assert.IsFalse(lateView.IsVisible);
                Assert.AreEqual(0, lateFlow.ReceivedIntents.Count);

                // Register spawn service into ServiceLocator (late registration)
                ServiceLocator.Register<ISpawnService>(lateSpawn);

                var updateMethod = typeof(GameOverPanelController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(updateMethod, "Update method must exist on GameOverPanelController");

                // First tick: binds late
                updateMethod.Invoke(lateController, null);

                // Second tick: idempotent check, must not duplicate subscription
                updateMethod.Invoke(lateController, null);

                // Trigger game over now
                lateSpawn.TriggerGameOver();

                // Assert exactly one ReportGameOver intent and overlay visible
                Assert.IsTrue(lateView.IsVisible);
                Assert.AreEqual(1, lateFlow.ReceivedIntents.Count);
                Assert.AreEqual(GameFlowIntent.ReportGameOver, lateFlow.ReceivedIntents[0]);
            }
            finally
            {
                ServiceLocator.ClearAll();
                if (lateOverlay != null) UnityEngine.Object.DestroyImmediate(lateOverlay);
                if (lateTryAgainGo != null) UnityEngine.Object.DestroyImmediate(lateTryAgainGo);
                if (lateHomeGo != null) UnityEngine.Object.DestroyImmediate(lateHomeGo);
                if (lateReviveGo != null) UnityEngine.Object.DestroyImmediate(lateReviveGo);
                if (lateGo != null) UnityEngine.Object.DestroyImmediate(lateGo);
            }
        }

        [Test]
        public void GameOverPanelView_Show_ImmediatelyActivatesOverlayAndSetsDimmerAlpha_AndBlocksRaycasts()
        {
            var testOverlayGo = new GameObject("TestOverlay");
            var testOverlayCg = testOverlayGo.AddComponent<CanvasGroup>();
            var testDimmerGo = new GameObject("Dimmer_FullBleed");
            testDimmerGo.transform.SetParent(testOverlayGo.transform);
            var testDimmerImg = testDimmerGo.AddComponent<Image>();
            testDimmerImg.color = new Color(0f, 0f, 0f, 0f);

            var testCardGo = new GameObject("GameOverCard");
            testCardGo.transform.SetParent(testOverlayGo.transform);
            var testCardCg = testCardGo.AddComponent<CanvasGroup>();
            var testCardTransition = testCardGo.AddComponent<BlockBlast.Features.UI.Animation.UIPanelTransitionView>();
            testCardTransition.CanvasGroup = testCardCg;
            testCardTransition.Panel = testCardGo.AddComponent<RectTransform>();
            testCardTransition.ShowDelay = 1.0f;

            var testViewGo = new GameObject("TestViewHolder");
            var testView = testViewGo.AddComponent<GameOverPanelView>();
            testView.ConfigureForTest(
                testOverlayGo,
                null,
                null,
                null,
                testCardTransition,
                testOverlayCg,
                testDimmerImg);

            try
            {
                testOverlayGo.SetActive(false);
                testView.Show();

                // Immediate overlay activation & dimmer shield
                Assert.IsTrue(testOverlayGo.activeSelf, "Overlay root must be active immediately on Show");
                Assert.AreEqual(1f, testOverlayCg.alpha, "Root CanvasGroup alpha must be 1 immediately");
                Assert.IsTrue(testOverlayCg.blocksRaycasts, "Root CanvasGroup must block raycasts immediately");
                Assert.AreEqual(0.45f, testDimmerImg.color.a, 0.001f, "Dimmer alpha must become visible immediately");

                // Card transition initiated with non-interactable gate during delay
                Assert.IsTrue(testCardGo.activeSelf, "Card GameObject must be active");
                Assert.IsFalse(testCardCg.interactable, "Card CanvasGroup must be non-interactable during show delay");

                // Hide resets dimmer and deactivates overlay
                testView.Hide();
                Assert.IsFalse(testOverlayGo.activeSelf, "Overlay root must be inactive on Hide");
                Assert.AreEqual(0f, testDimmerImg.color.a, 0.001f, "Dimmer alpha must be 0 on Hide");
                Assert.IsFalse(testOverlayCg.blocksRaycasts, "Root CanvasGroup must not block raycasts when hidden");
            }
            finally
            {
                testCardTransition.KillSequence();
                UnityEngine.Object.DestroyImmediate(testViewGo);
                UnityEngine.Object.DestroyImmediate(testOverlayGo);
            }
        }

        private sealed class FakeSpawnService : ISpawnService
        {
            public event Action<BlockModel[], Vector3[]> OnBatchSpawned;
            public event Action OnNoMovesLeft;
            public int ReviveCallCount { get; private set; }

            public void TriggerGameOver()
            {
                OnNoMovesLeft?.Invoke();
            }

            public bool TryReviveWithPlayableBatch()
            {
                ReviveCallCount++;
                return true;
            }

            public void SpawnBatch(int score) { }
            public void MarkSlotEmpty(int slotIndex) { }
        }

        private sealed class FakeAdService : IAdService
        {
            public bool ShouldRewardRevive { get; set; } = true;
            public int RecordFinalizedRunCalls { get; private set; }
            private int _revivesUsed;

            public bool IsRewardedReviveReady { get; set; } = true;
            public bool CanOfferRevive => _revivesUsed == 0;
            public GameOverAdPolicy AdPolicy => null;

            public void SetPlayBannerRequested(bool requested) { }
            public void BeginPlayRun() => _revivesUsed = 0;
            public void RecordFinalizedRun() => RecordFinalizedRunCalls++;

            public bool TryShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
            {
                if (CanOfferRevive && ShouldRewardRevive)
                {
                    _revivesUsed++;
                    onRewardGranted?.Invoke();
                    return true;
                }
                else
                {
                    onUnavailableOrFailed?.Invoke();
                    return false;
                }
            }

            public bool TryShowEligibleGameOverInterstitial(Action onClosedOrUnavailable)
            {
                onClosedOrUnavailable?.Invoke();
                return true;
            }
        }

        private sealed class FakeFinalizationService : IGameSessionFinalizationService
        {
            public int FinalizeCalls { get; private set; }
            public int CancelCalls { get; private set; }

            public bool IsFinalized => FinalizeCalls > 0;
            public bool IsPendingFinalization => false;

            public bool TryFinalizeCurrentRun()
            {
                if (FinalizeCalls > 0) return false;
                FinalizeCalls++;
                return true;
            }

            public void CancelPendingFinalization() => CancelCalls++;
        }
    }
}
