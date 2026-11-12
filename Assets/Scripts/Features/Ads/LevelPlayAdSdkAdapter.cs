using System;
using UnityEngine;
using Unity.Services.LevelPlay;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Concrete SDK adapter wrapping Unity LevelPlay.
    /// Safely guards against missing or empty configuration by delegating to DisabledAdSdkAdapter.
    /// </summary>
    public sealed class LevelPlayAdSdkAdapter : IAdSdkAdapter
    {
        private AdRuntimeSettings _settings;
        private IAdSdkAdapter _fallbackAdapter;
        private bool _isInitialized;

        private LevelPlayBannerAd _bannerAd;
        private LevelPlayRewardedAd _rewardedAd;
        private LevelPlayInterstitialAd _interstitialAd;

        private Action _onRewardGranted;
        private Action _onRewardFailed;
        private bool _rewardEarned;

        private Action _onInterstitialClosed;
        private bool _desiredBannerVisible;

        public bool IsInitialized => _fallbackAdapter != null ? _fallbackAdapter.IsInitialized : _isInitialized;

        public bool IsRewardedReviveReady
        {
            get
            {
                if (_fallbackAdapter != null) return _fallbackAdapter.IsRewardedReviveReady;
                return _rewardedAd != null && _rewardedAd.IsAdReady();
            }
        }

        public bool IsInterstitialReady
        {
            get
            {
                if (_fallbackAdapter != null) return _fallbackAdapter.IsInterstitialReady;
                return _interstitialAd != null && _interstitialAd.IsAdReady();
            }
        }

        public void Initialize(AdRuntimeSettings settings)
        {
            _settings = settings;

            if (settings == null || !settings.IsValid)
            {
                _fallbackAdapter = new DisabledAdSdkAdapter();
                _fallbackAdapter.Initialize(settings);
                return;
            }

            LevelPlay.OnInitSuccess += HandleInitSuccess;
            LevelPlay.OnInitFailed += HandleInitFailed;
            LevelPlay.Init(settings.AppKey, null);
        }

        public void SetBannerVisible(bool visible)
        {
            _desiredBannerVisible = visible;

            if (_fallbackAdapter != null)
            {
                _fallbackAdapter.SetBannerVisible(visible);
                return;
            }

            if (_bannerAd == null) return;

            if (visible)
            {
                _bannerAd.ShowAd();
            }
            else
            {
                _bannerAd.HideAd();
            }
        }

        public void ShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
        {
            if (_fallbackAdapter != null)
            {
                _fallbackAdapter.ShowRewardedRevive(onRewardGranted, onUnavailableOrFailed);
                return;
            }

            if (_rewardedAd == null || !_rewardedAd.IsAdReady())
            {
                onUnavailableOrFailed?.Invoke();
                return;
            }

            _onRewardGranted = onRewardGranted;
            _onRewardFailed = onUnavailableOrFailed;
            _rewardEarned = false;

            _rewardedAd.ShowAd();
        }

        public void ShowInterstitial(Action onClosedOrUnavailable)
        {
            if (_fallbackAdapter != null)
            {
                _fallbackAdapter.ShowInterstitial(onClosedOrUnavailable);
                return;
            }

            if (_interstitialAd == null || !_interstitialAd.IsAdReady())
            {
                onClosedOrUnavailable?.Invoke();
                return;
            }

            _onInterstitialClosed = onClosedOrUnavailable;
            _interstitialAd.ShowAd();
        }

        public void Destroy()
        {
            LevelPlay.OnInitSuccess -= HandleInitSuccess;
            LevelPlay.OnInitFailed -= HandleInitFailed;

            if (_bannerAd != null)
            {
                _bannerAd.OnAdLoaded -= HandleBannerLoaded;
                _bannerAd.OnAdLoadFailed -= HandleBannerLoadFailed;
                _bannerAd.DestroyAd();
                _bannerAd.Dispose();
                _bannerAd = null;
            }

            if (_rewardedAd != null)
            {
                _rewardedAd.OnAdLoaded -= HandleRewardedLoaded;
                _rewardedAd.OnAdRewarded -= HandleRewardedEarned;
                _rewardedAd.OnAdClosed -= HandleRewardedClosed;
                _rewardedAd.OnAdDisplayFailed -= HandleRewardedDisplayFailed;
                _rewardedAd.DestroyAd();
                _rewardedAd.Dispose();
                _rewardedAd = null;
            }

            if (_interstitialAd != null)
            {
                _interstitialAd.OnAdLoaded -= HandleInterstitialLoaded;
                _interstitialAd.OnAdClosed -= HandleInterstitialClosed;
                _interstitialAd.OnAdDisplayFailed -= HandleInterstitialDisplayFailed;
                _interstitialAd.DestroyAd();
                _interstitialAd.Dispose();
                _interstitialAd = null;
            }

            _fallbackAdapter?.Destroy();
            _fallbackAdapter = null;
        }

        private void HandleInitSuccess(LevelPlayConfiguration config)
        {
            _isInitialized = true;

            // Create Banner
            var position = _settings.BannerPosition == AdBannerPosition.Top
                ? LevelPlayBannerPosition.TopCenter
                : LevelPlayBannerPosition.BottomCenter;

            var bannerConfig = new LevelPlayBannerAd.Config.Builder()
                .SetSize(LevelPlayAdSize.BANNER)
                .SetPosition(position)
                .SetDisplayOnLoad(false)
                .SetRespectSafeArea(_settings.RespectSafeArea)
                .Build();

            _bannerAd = new LevelPlayBannerAd(_settings.BannerAdUnitId, bannerConfig);
            _bannerAd.OnAdLoaded += HandleBannerLoaded;
            _bannerAd.OnAdLoadFailed += HandleBannerLoadFailed;

            if (_desiredBannerVisible)
            {
                _bannerAd.ShowAd();
            }
            else
            {
                _bannerAd.HideAd();
            }

            _bannerAd.LoadAd();

            // Create Rewarded
            _rewardedAd = new LevelPlayRewardedAd(_settings.RewardedAdUnitId, null);
            _rewardedAd.OnAdLoaded += HandleRewardedLoaded;
            _rewardedAd.OnAdRewarded += HandleRewardedEarned;
            _rewardedAd.OnAdClosed += HandleRewardedClosed;
            _rewardedAd.OnAdDisplayFailed += HandleRewardedDisplayFailed;
            _rewardedAd.LoadAd();

            // Create Interstitial
            _interstitialAd = new LevelPlayInterstitialAd(_settings.InterstitialAdUnitId, null);
            _interstitialAd.OnAdLoaded += HandleInterstitialLoaded;
            _interstitialAd.OnAdClosed += HandleInterstitialClosed;
            _interstitialAd.OnAdDisplayFailed += HandleInterstitialDisplayFailed;
            _interstitialAd.LoadAd();
        }

        private void HandleInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"[LevelPlayAdSdkAdapter] LevelPlay init failed: {error?.ErrorMessage}");
            _fallbackAdapter = new DisabledAdSdkAdapter();
        }

        private void HandleBannerLoaded(LevelPlayAdInfo info)
        {
            if (_desiredBannerVisible)
            {
                _bannerAd?.ShowAd();
            }
            else
            {
                _bannerAd?.HideAd();
            }
        }

        private void HandleBannerLoadFailed(LevelPlayAdError error)
        {
            Debug.LogWarning($"[LevelPlayAdSdkAdapter] Banner load failed: {error?.ErrorMessage}");
        }

        private void HandleRewardedLoaded(LevelPlayAdInfo info)
        {
            // Ready for use.
        }

        private void HandleRewardedEarned(LevelPlayAdInfo info, LevelPlayReward reward)
        {
            _rewardEarned = true;
        }

        private void HandleRewardedClosed(LevelPlayAdInfo info)
        {
            var onGranted = _onRewardGranted;
            var onFailed = _onRewardFailed;
            bool earned = _rewardEarned;

            _onRewardGranted = null;
            _onRewardFailed = null;
            _rewardEarned = false;

            if (earned)
            {
                onGranted?.Invoke();
            }
            else
            {
                onFailed?.Invoke();
            }

            _rewardedAd?.LoadAd();
        }

        private void HandleRewardedDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error)
        {
            var onFailed = _onRewardFailed;
            _onRewardGranted = null;
            _onRewardFailed = null;
            _rewardEarned = false;

            onFailed?.Invoke();
            _rewardedAd?.LoadAd();
        }

        private void HandleInterstitialLoaded(LevelPlayAdInfo info)
        {
            // Ready for use.
        }

        private void HandleInterstitialClosed(LevelPlayAdInfo info)
        {
            var onClosed = _onInterstitialClosed;
            _onInterstitialClosed = null;

            onClosed?.Invoke();
            _interstitialAd?.LoadAd();
        }

        private void HandleInterstitialDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error)
        {
            var onClosed = _onInterstitialClosed;
            _onInterstitialClosed = null;

            onClosed?.Invoke();
            _interstitialAd?.LoadAd();
        }
    }
}
