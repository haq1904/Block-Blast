namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Service contract for explicitly controlling Play route banner visibility during scene transitions.
    /// </summary>
    public interface IPlayRouteBannerVisibilityService
    {
        void HideForRouteExit();
        void RestoreAfterCancelledRouteExit();
    }
}
