using System;
using BlockBlast.Features.WorldCustomization.Content;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public sealed class WorldCustomizationClientMetadataProvider : IWorldCustomizationClientMetadataProvider
    {
        private readonly WorldCustomizationCatalogSO _catalog;

        public int ProtocolVersion => WorldCustomizationCloudConstants.ProtocolVersion;

        public int ClientContentVersion => _catalog != null ? _catalog.ClientContentVersion : 1;

        public string ClientAppVersion => Application.version;

        public WorldCustomizationClientMetadataProvider(WorldCustomizationCatalogSO catalog)
        {
            _catalog = catalog;
        }
    }
}
