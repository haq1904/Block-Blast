using System;
using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public sealed class WorldReconcileResult
{
    public StoredWorldCustomizationState Candidate { get; }
    public bool HasChanges { get; }
    public IReadOnlyList<string> NewlyUnlockedWorldIds { get; }

    public WorldReconcileResult(
        StoredWorldCustomizationState candidate,
        bool hasChanges,
        IReadOnlyList<string> newlyUnlockedWorldIds)
    {
        Candidate = candidate;
        HasChanges = hasChanges;
        NewlyUnlockedWorldIds = newlyUnlockedWorldIds;
    }
}

public static class WorldCustomizationReconciler
{
    public static WorldReconcileResult Reconcile(
        StoredWorldCustomizationState current,
        WorldCustomizationServerCatalog catalog,
        PlayerProgressSnapshot progress,
        long serverNowUnixSeconds)
    {
        var candidate = current.Clone();
        bool hasChanges = false;
        var newlyUnlocked = new List<string>();

        var unlockedLookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < candidate.UnlockedWorlds.Count; i++)
        {
            unlockedLookup.Add(candidate.UnlockedWorlds[i].WorldId);
        }

        foreach (var kvp in catalog.Worlds)
        {
            var def = kvp.Value;
            if (!def.IsActive)
            {
                continue;
            }

            if (!unlockedLookup.Contains(def.WorldId))
            {
                var (isEligible, _) = WorldUnlockEvaluator.Evaluate(def, progress);
                if (isEligible)
                {
                    candidate.UnlockedWorlds.Add(new StoredUnlockedWorldRecord
                    {
                        WorldId = def.WorldId,
                        UnlockedAtUnixSeconds = serverNowUnixSeconds
                    });
                    unlockedLookup.Add(def.WorldId);
                    newlyUnlocked.Add(def.WorldId);
                    hasChanges = true;
                }
            }
        }

        if (current.LastEvaluatedServerCatalogVersion != catalog.ServerCatalogVersion)
        {
            candidate.LastEvaluatedServerCatalogVersion = catalog.ServerCatalogVersion;
            hasChanges = true;
        }

        if (catalog.Worlds.TryGetValue(candidate.SelectedWorldId, out var selectedDef))
        {
            if (!selectedDef.IsActive)
            {
                candidate.SelectedWorldId = "default";
                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            candidate.UpdatedAtUnixSeconds = serverNowUnixSeconds;
            candidate.UnlockedWorlds.Sort((a, b) => string.Compare(a.WorldId, b.WorldId, StringComparison.Ordinal));
        }

        return new WorldReconcileResult(candidate, hasChanges, newlyUnlocked);
    }
}
