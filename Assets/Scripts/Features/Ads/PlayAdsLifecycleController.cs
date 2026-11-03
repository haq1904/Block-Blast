using UnityEngine;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Controls banner ad visibility for the Play route.
    /// Activated by PlayScene composition / lifecycle, not scene-name inference.
    /// Requests persistent banner on enable/activation; releases on disable/teardown.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayAdsLifecycleController : MonoBehaviour
    {
        private IAdService _adService;
        private bool _isBannerRequested;

        public bool IsBannerRequested => _isBannerRequested;

        public void Initialize(IAdService adService)
        {
            _adService = adService;
        }

        private void OnEnable()
        {
            EnsureAdService();
            RequestBanner(true);
        }

        private void OnDisable()
        {
            RequestBanner(false);
        }

        private void OnDestroy()
        {
            RequestBanner(false);
        }

        public void RequestBanner(bool requested)
        {
            EnsureAdService();
            if (_adService != null)
            {
                _isBannerRequested = requested;
                _adService.SetPlayBannerRequested(requested);
            }
        }

        private void EnsureAdService()
        {
            if (_adService == null)
            {
                ServiceLocator.TryGet(out _adService);
            }
        }
    }
}
