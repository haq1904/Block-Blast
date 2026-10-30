using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldCustomizationReconcilerTest
{
    private WorldCustomizationServerCatalog CreateCatalog(params WorldCustomizationServerDefinition[] defs)
    {
        var dict = new Dictionary<string, WorldCustomizationServerDefinition>();
        foreach (var def in defs)
        {
            dict[def.WorldId] = def;
        }
        return new WorldCustomizationServerCatalog(1, 1, "test_hash", dict);
    }

    [Test]
    public void Reconcile_NoEligibleWorlds_PreservesExistingState()
    {
        var defaultDef = new WorldCustomizationServerDefinition("default", 1, true, new List<WorldCustomizationServerRequirement>());
        var natureDef = new WorldCustomizationServerDefinition("nature", 1, true, new List<WorldCustomizationServerRequirement>
        {
            new("req_score", "player.best_score", 1000)
        });
        var catalog = CreateCatalog(defaultDef, natureDef);

        var current = StoredWorldCustomizationState.CreateDefault(1700000000, 1);
        var progress = PlayerProgressSnapshot.CreateZero(5);

        var result = WorldCustomizationReconciler.Reconcile(current, catalog, progress, 1700000050);

        Assert.That(result.HasChanges, Is.False);
        Assert.That(result.NewlyUnlockedWorldIds, Is.Empty);
        Assert.That(result.Candidate.UnlockedWorlds.Count, Is.EqualTo(1));
        Assert.That(result.Candidate.UnlockedWorlds[0].WorldId, Is.EqualTo("default"));
    }

    [Test]
    public void Reconcile_EligibleWorld_UnlocksMonotonically()
    {
        var defaultDef = new WorldCustomizationServerDefinition("default", 1, true, new List<WorldCustomizationServerRequirement>());
        var natureDef = new WorldCustomizationServerDefinition("nature", 1, true, new List<WorldCustomizationServerRequirement>
        {
            new("req_score", "player.best_score", 500)
        });
        var catalog = CreateCatalog(defaultDef, natureDef);

        var current = StoredWorldCustomizationState.CreateDefault(1700000000, 1);
        var metrics = new Dictionary<string, long> { ["player.best_score"] = 600 };
        var progress = new PlayerProgressSnapshot(5, metrics);

        var result = WorldCustomizationReconciler.Reconcile(current, catalog, progress, 1700000050);

        Assert.That(result.HasChanges, Is.True);
        Assert.That(result.NewlyUnlockedWorldIds, Does.Contain("nature"));
        Assert.That(result.Candidate.UnlockedWorlds.Count, Is.EqualTo(2));
        Assert.That(result.Candidate.UpdatedAtUnixSeconds, Is.EqualTo(1700000050));
    }

    [Test]
    public void Reconcile_SelectedWorldBecomesInactive_FallsBackToDefault()
    {
        var defaultDef = new WorldCustomizationServerDefinition("default", 1, true, new List<WorldCustomizationServerRequirement>());
        var oldDef = new WorldCustomizationServerDefinition("retired_world", 1, false, new List<WorldCustomizationServerRequirement>());
        var catalog = CreateCatalog(defaultDef, oldDef);

        var current = StoredWorldCustomizationState.CreateDefault(1700000000, 1);
        current.SelectedWorldId = "retired_world";
        current.UnlockedWorlds.Add(new StoredUnlockedWorldRecord { WorldId = "retired_world", UnlockedAtUnixSeconds = 1700000000 });

        var progress = PlayerProgressSnapshot.CreateZero(1);
        var result = WorldCustomizationReconciler.Reconcile(current, catalog, progress, 1700000050);

        Assert.That(result.HasChanges, Is.True);
        Assert.That(result.Candidate.SelectedWorldId, Is.EqualTo("default"));
    }
}
