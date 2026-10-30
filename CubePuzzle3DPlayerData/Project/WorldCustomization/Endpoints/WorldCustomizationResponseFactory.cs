using System;
using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;

namespace CubePuzzle3DPlayerData.WorldCustomization.Endpoints;

public static class WorldCustomizationResponseFactory
{
    public static WorldCustomizationSnapshotContract CreateSnapshot(
        StoredWorldCustomizationState state,
        WorldCustomizationServerCatalog catalog,
        PlayerProgressSnapshot progress,
        long evaluatedAtUnixSeconds)
    {
        var unlockedLookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.UnlockedWorlds.Count; i++)
        {
            unlockedLookup.Add(state.UnlockedWorlds[i].WorldId);
        }

        var activeWorldDefs = new List<WorldCustomizationServerDefinition>();
        foreach (var kvp in catalog.Worlds)
        {
            if (kvp.Value.IsActive)
            {
                activeWorldDefs.Add(kvp.Value);
            }
        }

        activeWorldDefs.Sort((a, b) => string.Compare(a.WorldId, b.WorldId, StringComparison.Ordinal));

        var worldItems = new List<WorldItemContract>(activeWorldDefs.Count);
        for (int i = 0; i < activeWorldDefs.Count; i++)
        {
            var def = activeWorldDefs[i];
            bool isUnlocked = unlockedLookup.Contains(def.WorldId);
            var (_, evaluatedReqs) = WorldUnlockEvaluator.Evaluate(def, progress);

            worldItems.Add(new WorldItemContract
            {
                WorldId = def.WorldId,
                MinimumClientContentVersion = def.MinimumClientContentVersion,
                IsUnlocked = isUnlocked,
                Requirements = evaluatedReqs
            });
        }

        return new WorldCustomizationSnapshotContract
        {
            ProtocolVersion = WorldCustomizationProtocol.ProtocolVersion,
            ServerCatalogVersion = catalog.ServerCatalogVersion,
            WorldStateRevision = state.Revision,
            EvaluatedGameCenterRevision = progress.EvaluatedGameCenterRevision,
            SelectedWorldId = state.SelectedWorldId,
            EvaluatedAtUnixSeconds = evaluatedAtUnixSeconds,
            Worlds = worldItems
        };
    }
}
