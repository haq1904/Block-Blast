using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BlockBlast.Features.Ads.Test
{
    [TestFixture]
    public sealed class AdServiceTest
    {
        private FakeAdSdkAdapter _adapter;
        private GameOverAdPolicy _policy;
        private AdService _service;

        [SetUp]
        public void SetUp()
        {
            _adapter = new FakeAdSdkAdapter();
            _policy = new GameOverAdPolicy(() => 3);
            _service = new AdService(_adapter, _policy);
        }

        [Test]
        public void SetPlayBannerRequested_ControlsAdapterBannerVisibility()
        {
            Assert.IsFalse(_adapter.IsBannerVisible);

            _service.SetPlayBannerRequested(true);
            Assert.IsTrue(_adapter.IsBannerVisible);

            _service.SetPlayBannerRequested(false);
            Assert.IsFalse(_adapter.IsBannerVisible);
        }

        [Test]
        public void RewardedRevive_HidesBanner_AndRestoresAfterCompletion()
        {
            _service.SetPlayBannerRequested(true);
            Assert.IsTrue(_adapter.IsBannerVisible);

            _adapter.IsRewardedReviveReady = true;

            bool rewarded = false;
            Action completeAd = null;
            _adapter.OnShowRewarded = (onGrant, onFail) =>
            {
                completeAd = onGrant;
            };

            bool started = _service.TryShowRewardedRevive(() => rewarded = true, () => { });
            Assert.IsTrue(started);
            Assert.IsFalse(_adapter.IsBannerVisible, "Banner should be hidden while fullscreen ad is active");

            completeAd();
            Assert.IsTrue(rewarded);
            Assert.IsTrue(_adapter.IsBannerVisible, "Banner should be restored after fullscreen ad completes");
            Assert.IsFalse(_service.CanOfferRevive, "Revive should now be marked used");
        }

        [Test]
        public void RewardedRevive_UnavailableAdapter_FailsOpenImmediately()
        {
            _adapter.IsRewardedReviveReady = false;

            bool failed = false;
            bool started = _service.TryShowRewardedRevive(() => { }, () => failed = true);

            Assert.IsFalse(started);
            Assert.IsTrue(failed);
            Assert.IsTrue(_service.CanOfferRevive, "Revive should not be marked used if ad was not shown");
        }

        [Test]
        public void RewardedRevive_AlreadyUsed_RejectedImmediately()
        {
            _adapter.IsRewardedReviveReady = true;
            _policy.MarkReviveUsed();

            bool failed = false;
            bool started = _service.TryShowRewardedRevive(() => { }, () => failed = true);

            Assert.IsFalse(started);
            Assert.IsTrue(failed);
        }

        [Test]
        public void Interstitial_NotEligibleUntilThreshold_InvokesContinuationImmediately()
        {
            _adapter.IsInterstitialReady = true;

            // Run 1: completedGames = 1, threshold = 3 -> not eligible
            _service.RecordFinalizedRun();
            bool continued = false;
            bool shown = _service.TryShowEligibleGameOverInterstitial(() => continued = true);

            Assert.IsFalse(shown);
            Assert.IsTrue(continued);
            Assert.AreEqual(1, _policy.CompletedGamesCount);
            Assert.AreEqual(0, _adapter.ShowInterstitialCalls);
        }

        [Test]
        public void Interstitial_EligibleAtThreshold_HidesBannerAndRestoresAfterClose()
        {
            _service.SetPlayBannerRequested(true);
            _adapter.IsInterstitialReady = true;

            // Advance to threshold (3)
            _service.RecordFinalizedRun();
            _service.TryShowEligibleGameOverInterstitial(() => { }); // run 1
            _service.RecordFinalizedRun();
            _service.TryShowEligibleGameOverInterstitial(() => { }); // run 2

            Assert.AreEqual(2, _policy.CompletedGamesCount);
            Assert.IsFalse(_policy.IsInterstitialEligible);

            Action closeAd = null;
            _adapter.OnShowInterstitial = onClose => closeAd = onClose;

            bool closed = false;
            _service.RecordFinalizedRun();
            bool shown = _service.TryShowEligibleGameOverInterstitial(() => closed = true); // run 3

            Assert.IsTrue(shown);
            Assert.AreEqual(1, _adapter.ShowInterstitialCalls);
            Assert.IsFalse(_adapter.IsBannerVisible, "Banner should be hidden during interstitial");

            closeAd();
            Assert.IsTrue(closed);
            Assert.IsTrue(_adapter.IsBannerVisible, "Banner should be restored after interstitial");
        }

        [Test]
        public void Interstitial_EligibleButAdapterNotReady_RerollsThresholdAndContinues()
        {
            _adapter.IsInterstitialReady = false;

            var queue = new Queue<int>(new[] { 3, 4 });
            var customPolicy = new GameOverAdPolicy(() => queue.Dequeue());
            var service = new AdService(_adapter, customPolicy);

            service.RecordFinalizedRun();
            service.TryShowEligibleGameOverInterstitial(() => { }); // 1
            service.RecordFinalizedRun();
            service.TryShowEligibleGameOverInterstitial(() => { }); // 2

            bool continued = false;
            service.RecordFinalizedRun();
            bool shown = service.TryShowEligibleGameOverInterstitial(() => continued = true); // 3 (eligible)

            Assert.IsFalse(shown);
            Assert.IsTrue(continued);
            Assert.AreEqual(0, customPolicy.CompletedGamesCount, "Threshold should be rerolled after eligible attempt");
            Assert.AreEqual(4, customPolicy.CurrentThreshold);
        }

        [Test]
        public void BeginPlayRun_ResetsReviveState_AndPreservesCompletedCount()
        {
            _service.RecordFinalizedRun();
            _service.RecordFinalizedRun();
            _policy.MarkReviveUsed();

            Assert.IsFalse(_service.CanOfferRevive);
            Assert.AreEqual(2, _policy.CompletedGamesCount);

            _service.BeginPlayRun();

            Assert.IsTrue(_service.CanOfferRevive, "New run must reset revive-used state");
            Assert.AreEqual(2, _policy.CompletedGamesCount, "New run must preserve accumulated completed games count");
        }

        private sealed class FakeAdSdkAdapter : IAdSdkAdapter
        {
            public bool IsInitialized { get; set; } = true;
            public bool IsRewardedReviveReady { get; set; }
            public bool IsInterstitialReady { get; set; }
            public bool IsBannerVisible { get; private set; }
            public int ShowInterstitialCalls { get; private set; }

            public Action<Action, Action> OnShowRewarded;
            public Action<Action> OnShowInterstitial;

            public void Initialize(AdRuntimeSettings settings) { }

            public void SetBannerVisible(bool visible)
            {
                IsBannerVisible = visible;
            }

            public void ShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
            {
                if (OnShowRewarded != null)
                {
                    OnShowRewarded.Invoke(onRewardGranted, onUnavailableOrFailed);
                }
                else
                {
                    onRewardGranted?.Invoke();
                }
            }

            public void ShowInterstitial(Action onClosedOrUnavailable)
            {
                ShowInterstitialCalls++;
                if (OnShowInterstitial != null)
                {
                    OnShowInterstitial.Invoke(onClosedOrUnavailable);
                }
                else
                {
                    onClosedOrUnavailable?.Invoke();
                }
            }

            public void Destroy() { }
        }
    }
}
