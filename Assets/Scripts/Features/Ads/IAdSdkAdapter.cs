using System;

namespace BlockBlast.Features.Ads
{
    public interface IAdSdkAdapter
    {
        bool IsInitialized { get; }
        bool IsRewardedReviveReady { get; }
        bool IsInterstitialReady { get; }
        void Initialize(AdRuntimeSettings settings);
        void SetBannerVisible(bool visible);
        void ShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed);
        void ShowInterstitial(Action onClosedOrUnavailable);
        void Destroy();
    }
}
