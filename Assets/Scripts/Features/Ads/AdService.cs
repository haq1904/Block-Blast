using System;
using UnityEngine;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Coordinates gameplay ad requests, banner visibility lifecycle around fullscreen ads,
    /// and Game Over interstitial / revive policy.
    /// </summary>
    public sealed class AdService : IAdService
    {
        private readonly IAdSdkAdapter _adapter;
        private readonly GameOverAdPolicy _policy;

        private bool _isPlayBannerRequested;
        private bool _isFullscreenActive;
        private bool _isShowingRewarded;
        private bool _isShowingInterstitial;

        public bool IsRewardedReviveReady => _adapter.IsRewardedReviveReady;
        public bool CanOfferRevive => _policy.CanOfferRevive;
        public GameOverAdPolicy AdPolicy => _policy;

        public AdService(IAdSdkAdapter adapter = null, GameOverAdPolicy policy = null)
        {
            _adapter = adapter ?? new DisabledAdSdkAdapter();
            _policy = policy ?? new GameOverAdPolicy();
            UpdateBannerVisibility();
        }

        public void SetPlayBannerRequested(bool requested)
        {
            _isPlayBannerRequested = requested;
            UpdateBannerVisibility();
        }

        public bool TryShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
        {
            if (!_policy.CanOfferRevive)
            {
                onUnavailableOrFailed?.Invoke();
                return false;
            }

            if (_isShowingRewarded || _isShowingInterstitial || !_adapter.IsRewardedReviveReady)
            {
                onUnavailableOrFailed?.Invoke();
                return false;
            }

            _isFullscreenActive = true;
            _isShowingRewarded = true;
            UpdateBannerVisibility();

            bool callbackInvoked = false;
            _adapter.ShowRewardedRevive(
                onRewardGranted: () =>
                {
                    if (callbackInvoked) return;
                    callbackInvoked = true;
                    _policy.MarkReviveUsed();
                    _isFullscreenActive = false;
                    _isShowingRewarded = false;
                    UpdateBannerVisibility();
                    onRewardGranted?.Invoke();
                },
                onUnavailableOrFailed: () =>
                {
                    if (callbackInvoked) return;
                    callbackInvoked = true;
                    _isFullscreenActive = false;
                    _isShowingRewarded = false;
                    UpdateBannerVisibility();
                    onUnavailableOrFailed?.Invoke();
                });

            return true;
        }

        public void BeginPlayRun()
        {
            _policy.ResetRunState();
            _isFullscreenActive = false;
            _isShowingRewarded = false;
            _isShowingInterstitial = false;
            UpdateBannerVisibility();
        }

        public void RecordFinalizedRun()
        {
            _policy.RecordCompletedGame();
        }

        public bool TryShowEligibleGameOverInterstitial(Action onClosedOrUnavailable)
        {
            if (!_policy.IsInterstitialEligible)
            {
                onClosedOrUnavailable?.Invoke();
                return false;
            }

            // Once eligible, an attempt occurs regardless of whether the SDK adapter is ready.
            _policy.OnInterstitialAttempted();

            if (_isShowingRewarded || _isShowingInterstitial || !_adapter.IsInterstitialReady)
            {
                onClosedOrUnavailable?.Invoke();
                return false;
            }

            _isFullscreenActive = true;
            _isShowingInterstitial = true;
            UpdateBannerVisibility();

            bool callbackInvoked = false;
            _adapter.ShowInterstitial(() =>
            {
                if (callbackInvoked) return;
                callbackInvoked = true;
                _isFullscreenActive = false;
                _isShowingInterstitial = false;
                UpdateBannerVisibility();
                onClosedOrUnavailable?.Invoke();
            });

            return true;
        }

        private void UpdateBannerVisibility()
        {
            bool shouldShow = _isPlayBannerRequested && !_isFullscreenActive;
            _adapter.SetBannerVisible(shouldShow);
        }
    }
}
