using System.IO;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.CloudServices.Retry;
using BlockBlast.Features.PlayerSession;
using BlockBlast.Features.WorldCustomization.Cloud.Gateway;
using BlockBlast.Features.WorldCustomization.Cloud.Mapping;
using BlockBlast.Features.WorldCustomization.Cloud.Persistence;
using BlockBlast.Features.WorldCustomization.Content;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    [DefaultExecutionOrder(-95)]
    public sealed class WorldCustomizationCloudServiceHost : MonoBehaviour
    {
        [SerializeField] private WorldCustomizationCatalogSO _catalog;

        private WorldCustomizationCloudService _service;
        private bool _ownsRegistration;

        public bool OwnsRegistration => _ownsRegistration;
        public IWorldCustomizationCloudService Service => _service;

        private void Start()
        {
            if (ServiceLocator.TryGet<IWorldCustomizationCloudService>(out _))
            {
                Debug.LogWarning("[WorldCustomizationCloudServiceHost] Another IWorldCustomizationCloudService is already registered. Disabling duplicate host.", this);
                enabled = false;
                return;
            }

            if (!ServiceLocator.TryGet<ICloudInitializationService>(out var initService))
            {
                Debug.LogError("[WorldCustomizationCloudServiceHost] ICloudInitializationService not found in ServiceLocator.", this);
                return;
            }

            string cacheRootDir = Path.Combine(Application.persistentDataPath, "WorldCustomization");
            var cache = new FileWorldCustomizationSnapshotCache(cacheRootDir);
            var gateway = new UnityWorldCustomizationCloudGateway();
            var metadata = new WorldCustomizationClientMetadataProvider(_catalog);
            var mapper = new WorldCustomizationContractMapper();
            var retryDelay = new TaskCloudRetryDelay();

            _service = new WorldCustomizationCloudService(
                initService,
                gateway,
                cache,
                metadata,
                retryDelay,
                mapper);

            ServiceLocator.Register<IWorldCustomizationCloudService>(_service);
            _ownsRegistration = true;
        }

        private void OnDestroy()
        {
            if (_ownsRegistration && _service != null)
            {
                ServiceLocator.Unregister<IWorldCustomizationCloudService>(_service);
                _service.Dispose();
                _service = null;
                _ownsRegistration = false;
            }
        }
    }
}
