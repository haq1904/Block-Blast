using System;
using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Cloud;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Cloud.Persistence
{
    public sealed class WorldCustomizationCacheSerializer
    {
        public string SerializeEnvelope(
            WorldCustomizationCacheScope scope,
            WorldCustomizationSnapshot snapshot,
            long savedAtUnixSeconds)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var snapshotDto = new WorldCustomizationSnapshotCacheDto
            {
                protocolVersion = snapshot.ProtocolVersion,
                serverCatalogVersion = snapshot.ServerCatalogVersion,
                worldStateRevision = snapshot.WorldStateRevision,
                evaluatedGameCenterRevision = snapshot.EvaluatedGameCenterRevision,
                selectedWorldId = snapshot.SelectedWorldId,
                evaluatedAtUnixSeconds = snapshot.EvaluatedAtUnixSeconds,
                worlds = new List<WorldItemCacheDto>(snapshot.Worlds.Count)
            };

            for (int i = 0; i < snapshot.Worlds.Count; i++)
            {
                var w = snapshot.Worlds[i];
                if (w == null) continue;

                var wDto = new WorldItemCacheDto
                {
                    worldId = w.WorldId,
                    minimumClientContentVersion = w.MinimumClientContentVersion,
                    isUnlocked = w.IsUnlocked,
                    requirements = new List<WorldRequirementCacheDto>(w.Requirements.Count)
                };

                for (int j = 0; j < w.Requirements.Count; j++)
                {
                    var r = w.Requirements[j];
                    if (r == null) continue;

                    wDto.requirements.Add(new WorldRequirementCacheDto
                    {
                        requirementId = r.RequirementId,
                        currentValue = r.CurrentValue,
                        targetValue = r.TargetValue,
                        isCompleted = r.IsCompleted
                    });
                }

                snapshotDto.worlds.Add(wDto);
            }

            var envelope = new WorldCustomizationCacheEnvelopeDto
            {
                cacheSchemaVersion = WorldCustomizationCloudConstants.CacheSchemaVersion,
                environmentName = scope.EnvironmentName,
                playerScopeHash = scope.HashedPlayerId,
                savedAtUnixSeconds = savedAtUnixSeconds,
                snapshot = snapshotDto
            };

            return JsonUtility.ToJson(envelope, prettyPrint: false);
        }

        public bool TryDeserializeEnvelope(
            string json,
            WorldCustomizationCacheScope scope,
            out WorldCustomizationSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "JSON string is null or whitespace.";
                return false;
            }

            WorldCustomizationCacheEnvelopeDto envelope;
            try
            {
                envelope = JsonUtility.FromJson<WorldCustomizationCacheEnvelopeDto>(json);
            }
            catch (Exception ex)
            {
                error = $"JSON parse failure: {ex.Message}";
                return false;
            }

            if (envelope == null)
            {
                error = "Deserialized envelope is null.";
                return false;
            }

            if (envelope.cacheSchemaVersion != WorldCustomizationCloudConstants.CacheSchemaVersion)
            {
                error = $"CacheSchemaVersion mismatch: expected {WorldCustomizationCloudConstants.CacheSchemaVersion}, got {envelope.cacheSchemaVersion}.";
                return false;
            }

            if (!string.Equals(envelope.environmentName, scope.EnvironmentName, StringComparison.Ordinal))
            {
                error = $"Environment mismatch: expected '{scope.EnvironmentName}', got '{envelope.environmentName}'.";
                return false;
            }

            if (!string.Equals(envelope.playerScopeHash, scope.HashedPlayerId, StringComparison.Ordinal))
            {
                error = $"PlayerScopeHash mismatch: expected '{scope.HashedPlayerId}', got '{envelope.playerScopeHash}'.";
                return false;
            }

            var sDto = envelope.snapshot;
            if (sDto == null)
            {
                error = "Snapshot DTO inside envelope is null.";
                return false;
            }

            if (sDto.protocolVersion != WorldCustomizationCloudConstants.ProtocolVersion)
            {
                error = $"ProtocolVersion mismatch: expected {WorldCustomizationCloudConstants.ProtocolVersion}, got {sDto.protocolVersion}.";
                return false;
            }

            if (sDto.worldStateRevision < 0 || sDto.evaluatedGameCenterRevision < 0)
            {
                error = "Snapshot revisions cannot be negative.";
                return false;
            }

            if (sDto.worlds == null)
            {
                error = "Worlds list is null in cached snapshot.";
                return false;
            }

            var mappedWorlds = new List<WorldCustomizationSnapshotItem>(sDto.worlds.Count);
            for (int i = 0; i < sDto.worlds.Count; i++)
            {
                var wDto = sDto.worlds[i];
                if (wDto == null || string.IsNullOrWhiteSpace(wDto.worldId))
                {
                    error = $"World DTO at index {i} is null or has empty ID.";
                    return false;
                }

                var mappedReqs = new List<WorldCustomizationSnapshotRequirementItem>();
                if (wDto.requirements != null)
                {
                    for (int j = 0; j < wDto.requirements.Count; j++)
                    {
                        var rDto = wDto.requirements[j];
                        if (rDto == null || string.IsNullOrWhiteSpace(rDto.requirementId))
                        {
                            continue;
                        }

                        mappedReqs.Add(new WorldCustomizationSnapshotRequirementItem(
                            rDto.requirementId,
                            rDto.currentValue,
                            rDto.targetValue,
                            rDto.isCompleted));
                    }
                }

                mappedWorlds.Add(new WorldCustomizationSnapshotItem(
                    wDto.worldId,
                    wDto.minimumClientContentVersion,
                    wDto.isUnlocked,
                    mappedReqs));
            }

            snapshot = new WorldCustomizationSnapshot(
                sDto.protocolVersion,
                sDto.serverCatalogVersion,
                sDto.worldStateRevision,
                sDto.evaluatedGameCenterRevision,
                sDto.selectedWorldId,
                sDto.evaluatedAtUnixSeconds,
                mappedWorlds);

            return true;
        }
    }
}
