using System;

namespace BlockBlast.Features.Ads
{
    public interface IAdService
    {
        bool IsRewardedReviveReady { get; }
        bool CanOfferRevive { get; }
        GameOverAdPolicy AdPolicy { get; }
        void SetPlayBannerRequested(bool requested);
        void BeginPlayRun();
        void RecordFinalizedRun();
        bool TryShowRewardedRevive(Action onRewardGranted, Action onUnavailableOrFailed);
        bool TryShowEligibleGameOverInterstitial(Action onClosedOrUnavailable);
    }
}
