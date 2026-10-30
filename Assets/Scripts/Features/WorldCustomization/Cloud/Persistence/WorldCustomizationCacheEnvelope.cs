using System;
using System.Collections.Generic;

namespace BlockBlast.Features.WorldCustomization.Cloud.Persistence
{
    [Serializable]
    public sealed class WorldCustomizationCacheEnvelopeDto
    {
        public int cacheSchemaVersion;
        public string environmentName;
        public string playerScopeHash;
        public long savedAtUnixSeconds;
        public WorldCustomizationSnapshotCacheDto snapshot;
    }

    [Serializable]
    public sealed class WorldCustomizationSnapshotCacheDto
    {
        public int protocolVersion;
        public int serverCatalogVersion;
        public long worldStateRevision;
        public long evaluatedGameCenterRevision;
        public string selectedWorldId;
        public long evaluatedAtUnixSeconds;
        public List<WorldItemCacheDto> worlds = new();
    }

    [Serializable]
    public sealed class WorldItemCacheDto
    {
        public string worldId;
        public int minimumClientContentVersion;
        public bool isUnlocked;
        public List<WorldRequirementCacheDto> requirements = new();
    }

    [Serializable]
    public sealed class WorldRequirementCacheDto
    {
        public string requirementId;
        public long currentValue;
        public long targetValue;
        public bool isCompleted;
    }
}
