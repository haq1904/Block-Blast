using UnityEngine;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// MonoBehaviour host managing lifecycle and ServiceLocator registration of IAdService.
    /// Serializes AdRuntimeSettings with empty defaults for fail-open editor development.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AdServiceHost : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Ad runtime configuration for LevelPlay and banner layout.")]
        private AdRuntimeSettings _settings = new AdRuntimeSettings();

        private IAdSdkAdapter _adapter;
        private IAdService _service;
        private bool _ownsRegistration;

        public IAdService Service => _service;
        public bool OwnsRegistration => _ownsRegistration;
        public AdRuntimeSettings Settings => _settings;

        private void Awake()
        {
            if (ServiceLocator.TryGet<IAdService>(out _))
            {
                Debug.LogWarning("[AdServiceHost] Another IAdService is already registered. Disabling duplicate host.", this);
                enabled = false;
                return;
            }

            _adapter = new LevelPlayAdSdkAdapter();
            _adapter.Initialize(_settings);

            _service = new AdService(_adapter);
            ServiceLocator.Register<IAdService>(_service);
            _ownsRegistration = true;
        }

        private void OnDestroy()
        {
            if (_ownsRegistration)
            {
                ServiceLocator.Unregister(_service);
                _ownsRegistration = false;
            }

            if (_adapter != null)
            {
                _adapter.Destroy();
                _adapter = null;
            }
        }
    }
}
