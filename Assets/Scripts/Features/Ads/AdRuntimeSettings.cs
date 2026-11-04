using System;
using UnityEngine;

namespace BlockBlast.Features.Ads
{
    public enum AdBannerPosition
    {
        Top = 0,
        Bottom = 1
    }

    [Serializable]
    public sealed class AdRuntimeSettings
    {
        [Tooltip("LevelPlay App Key for current platform.")]
        [SerializeField] private string _appKey = "";

        [Tooltip("Ad Unit ID for Banner.")]
        [SerializeField] private string _bannerAdUnitId = "";

        [Tooltip("Ad Unit ID for Rewarded Video (Revive).")]
        [SerializeField] private string _rewardedAdUnitId = "";

        [Tooltip("Ad Unit ID for Interstitial.")]
        [SerializeField] private string _interstitialAdUnitId = "";

        [Tooltip("Banner display position.")]
        [SerializeField] private AdBannerPosition _bannerPosition = AdBannerPosition.Top;

        [Tooltip("Whether banner respects device safe area.")]
        [SerializeField] private bool _respectSafeArea = true;

        public string AppKey
        {
            get => _appKey;
            set => _appKey = value;
        }

        public string BannerAdUnitId
        {
            get => _bannerAdUnitId;
            set => _bannerAdUnitId = value;
        }

        public string RewardedAdUnitId
        {
            get => _rewardedAdUnitId;
            set => _rewardedAdUnitId = value;
        }

        public string InterstitialAdUnitId
        {
            get => _interstitialAdUnitId;
            set => _interstitialAdUnitId = value;
        }

        public AdBannerPosition BannerPosition
        {
            get => _bannerPosition;
            set => _bannerPosition = value;
        }

        public bool RespectSafeArea
        {
            get => _respectSafeArea;
            set => _respectSafeArea = value;
        }

        /// <summary>
        /// True only when AppKey and all ad unit IDs are configured and non-empty.
        /// When false, LevelPlay initialization is skipped and fail-open behavior is used.
        /// </summary>
        public bool IsValid =>
            !string.IsNullOrWhiteSpace(_appKey) &&
            !string.IsNullOrWhiteSpace(_bannerAdUnitId) &&
            !string.IsNullOrWhiteSpace(_rewardedAdUnitId) &&
            !string.IsNullOrWhiteSpace(_interstitialAdUnitId);
    }
}
