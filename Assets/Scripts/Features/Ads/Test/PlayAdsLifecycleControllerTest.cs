using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Ads.Test
{
    [TestFixture]
    public sealed class PlayAdsLifecycleControllerTest
    {
        private GameObject _go;
        private PlayAdsLifecycleController _controller;
        private FakeAdService _adService;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("PlayAdsLifecycleControllerTest");
            _controller = _go.AddComponent<PlayAdsLifecycleController>();
            _adService = new FakeAdService();
            _controller.Initialize(_adService);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                Object.DestroyImmediate(_go);
            }
        }

        [Test]
        public void RequestBanner_UpdatesAdService()
        {
            _controller.RequestBanner(true);
            Assert.IsTrue(_adService.IsPlayBannerRequested);
            Assert.IsTrue(_controller.IsBannerRequested);

            _controller.RequestBanner(false);
            Assert.IsFalse(_adService.IsPlayBannerRequested);
            Assert.IsFalse(_controller.IsBannerRequested);
        }

        private sealed class FakeAdService : IAdService
        {
            public bool IsRewardedReviveReady => false;
            public bool CanOfferRevive => false;
            public GameOverAdPolicy AdPolicy => null;
            public bool IsPlayBannerRequested { get; private set; }

            public void SetPlayBannerRequested(bool requested)
            {
                IsPlayBannerRequested = requested;
            }

            public bool TryShowRewardedRevive(System.Action onRewardGranted, System.Action onUnavailableOrFailed)
            {
                onUnavailableOrFailed?.Invoke();
                return false;
            }

            public bool TryShowGameOverInterstitial(System.Action onClosedOrUnavailable)
            {
                onClosedOrUnavailable?.Invoke();
                return false;
            }

            public void ResetRunState() { }
        }
    }
}
