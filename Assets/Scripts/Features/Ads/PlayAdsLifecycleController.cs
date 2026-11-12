using UnityEngine;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Controls banner ad visibility for the Play route.
    /// Activated by PlayScene composition / lifecycle, not scene-name inference.
    /// Requests persistent banner on enable/activation; releases on disable/teardown.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayAdsLifecycleController : MonoBehaviour, IPlayRouteBannerVisibilityService
    {
        private IAdService _adService;
        private bool _isBannerRequested;
        private bool _hasBegunPlayRun;
        private bool _isRegisteredAsVisibilityService;

        public bool IsBannerRequested => _isBannerRequested;

        public void Initialize(IAdService adService)
        {
            _adService = adService;
            if (!_hasBegunPlayRun && _adService != null && isActiveAndEnabled)
            {
                _hasBegunPlayRun = true;
                _adService.BeginPlayRun();
            }
        }

        private void OnEnable()
        {
            EnsureAdService();
            RegisterVisibilityService();

            if (!_hasBegunPlayRun && _adService != null)
            {
                _hasBegunPlayRun = true;
                _adService.BeginPlayRun();
            }
            RequestBanner(true);
        }

        private void Start()
        {
            EnsureAdService();
            RegisterVisibilityService();

            if (!_hasBegunPlayRun && _adService != null)
            {
                _hasBegunPlayRun = true;
                _adService.BeginPlayRun();
            }
        }

        private void OnDisable()
        {
            RequestBanner(false);
            UnregisterVisibilityService();
        }

        private void OnDestroy()
        {
            RequestBanner(false);
            UnregisterVisibilityService();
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

        public void HideForRouteExit()
        {
            RequestBanner(false);
        }

        public void RestoreAfterCancelledRouteExit()
        {
            if (isActiveAndEnabled)
            {
                RequestBanner(true);
            }
        }

        private void RegisterVisibilityService()
        {
            if (!_isRegisteredAsVisibilityService)
            {
                ServiceLocator.Register<IPlayRouteBannerVisibilityService>(this);
                _isRegisteredAsVisibilityService = true;
            }
        }

        private void UnregisterVisibilityService()
        {
            if (_isRegisteredAsVisibilityService)
            {
                ServiceLocator.Unregister<IPlayRouteBannerVisibilityService>(this);
                _isRegisteredAsVisibilityService = false;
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
