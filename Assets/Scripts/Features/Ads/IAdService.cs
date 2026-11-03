using System;

namespace BlockBlast.Features.Ads
{
    public interface IAdService
    {
        bool IsRewardedReviveReady { get; }
        bool CanOfferRevive { get; }
        GameOverAdPolicy AdPolicy { get; }
        void SetPlayBannerRequested(bool requested);
        bool TryShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed);
        bool TryShowGameOverInterstitial(Action onClosedOrUnavailable);
        void ResetRunState();
    }
}
