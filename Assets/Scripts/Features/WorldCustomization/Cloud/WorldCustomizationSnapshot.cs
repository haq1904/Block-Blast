using System;
using System.Collections.Generic;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public sealed class WorldCustomizationSnapshot
    {
        public static readonly WorldCustomizationSnapshot Empty = new(
            protocolVersion: WorldCustomizationCloudConstants.ProtocolVersion,
            serverCatalogVersion: 0,
            worldStateRevision: 0,
            evaluatedGameCenterRevision: 0,
            selectedWorldId: string.Empty,
            evaluatedAtUnixSeconds: 0,
            worlds: Array.Empty<WorldCustomizationSnapshotItem>());

        public int ProtocolVersion { get; }
        public int ServerCatalogVersion { get; }
        public long WorldStateRevision { get; }
        public long EvaluatedGameCenterRevision { get; }
        public string SelectedWorldId { get; }
        public string ActiveWorldId => SelectedWorldId;
        public long EvaluatedAtUnixSeconds { get; }
        public IReadOnlyList<WorldCustomizationSnapshotItem> Worlds { get; }

        public WorldCustomizationSnapshot(
            int protocolVersion,
            int serverCatalogVersion,
            long worldStateRevision,
            long evaluatedGameCenterRevision,
            string selectedWorldId,
            long evaluatedAtUnixSeconds,
            IReadOnlyList<WorldCustomizationSnapshotItem> worlds)
        {
            ProtocolVersion = protocolVersion;
            ServerCatalogVersion = serverCatalogVersion;
            WorldStateRevision = worldStateRevision;
            EvaluatedGameCenterRevision = evaluatedGameCenterRevision;
            SelectedWorldId = selectedWorldId ?? string.Empty;
            EvaluatedAtUnixSeconds = evaluatedAtUnixSeconds;
            Worlds = worlds ?? Array.Empty<WorldCustomizationSnapshotItem>();
        }

        public bool TryGetWorld(string worldId, out WorldCustomizationSnapshotItem world)
        {
            if (string.IsNullOrEmpty(worldId))
            {
                world = null;
                return false;
            }

            for (int i = 0; i < Worlds.Count; i++)
            {
                var item = Worlds[i];
                if (item != null && string.Equals(item.WorldId, worldId, StringComparison.OrdinalIgnoreCase))
                {
                    world = item;
                    return true;
                }
            }

            world = null;
            return false;
        }
    }

    public sealed class WorldCustomizationSnapshotItem
    {
        public string WorldId { get; }
        public int MinimumClientContentVersion { get; }
        public bool IsUnlocked { get; }
        public IReadOnlyList<WorldCustomizationSnapshotRequirementItem> Requirements { get; }

        public WorldCustomizationSnapshotItem(
            string worldId,
            int minimumClientContentVersion,
            bool isUnlocked,
            IReadOnlyList<WorldCustomizationSnapshotRequirementItem> requirements)
        {
            WorldId = worldId ?? string.Empty;
            MinimumClientContentVersion = minimumClientContentVersion;
            IsUnlocked = isUnlocked;
            Requirements = requirements ?? Array.Empty<WorldCustomizationSnapshotRequirementItem>();
        }
    }

    public sealed class WorldCustomizationSnapshotRequirementItem
    {
        public string RequirementId { get; }
        public long CurrentValue { get; }
        public long TargetValue { get; }
        public bool IsCompleted { get; }

        public WorldCustomizationSnapshotRequirementItem(
            string requirementId,
            long currentValue,
            long targetValue,
            bool isCompleted)
        {
            RequirementId = requirementId ?? string.Empty;
            CurrentValue = currentValue;
            TargetValue = targetValue;
            IsCompleted = isCompleted;
        }
    }
}
