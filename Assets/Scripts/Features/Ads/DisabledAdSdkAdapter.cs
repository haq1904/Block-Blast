using System;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Fail-open SDK adapter used when configuration is blank or SDK is disabled.
    /// Never blocks gameplay or throws exceptions; immediately executes unavailable/closed callbacks.
    /// </summary>
    public sealed class DisabledAdSdkAdapter : IAdSdkAdapter
    {
        public bool IsInitialized => false;
        public bool IsRewardedReviveReady => false;
        public bool IsInterstitialReady => false;

        public void Initialize(AdRuntimeSettings settings)
        {
            // Intentionally no-op; stays disabled.
        }

        public void SetBannerVisible(bool visible)
        {
            // No native banner to show or hide.
        }

        public void ShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed)
        {
            onUnavailableOrFailed?.Invoke();
        }

        public void ShowInterstitial(Action onClosedOrUnavailable)
        {
            onClosedOrUnavailable?.Invoke();
        }

        public void Destroy()
        {
            // No resources to release.
        }
    }
}
