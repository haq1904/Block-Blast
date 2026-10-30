using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldSelectionCommandTest
{
    private WorldCustomizationServerCatalog CreateCatalog()
    {
        var dict = new Dictionary<string, WorldCustomizationServerDefinition>
        {
            ["default"] = new("default", 1, true, new List<WorldCustomizationServerRequirement>()),
            ["nature"] = new("nature", 1, true, new List<WorldCustomizationServerRequirement>()),
            ["future"] = new("future", 2, true, new List<WorldCustomizationServerRequirement>()),
            ["inactive"] = new("inactive", 1, false, new List<WorldCustomizationServerRequirement>())
        };
        return new WorldCustomizationServerCatalog(1, 1, "hash", dict);
    }

    [Test]
    public void Execute_UnknownWorld_ReturnsWorldUnknown()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);

        var result = WorldSelectionCommand.Execute(candidate, catalog, "unknown_world", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.Rejected));
        Assert.That(result.ErrorCode, Is.EqualTo(WorldCustomizationErrors.WorldUnknown));
    }

    [Test]
    public void Execute_InactiveWorld_ReturnsWorldInactive()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);

        var result = WorldSelectionCommand.Execute(candidate, catalog, "inactive", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.Rejected));
        Assert.That(result.ErrorCode, Is.EqualTo(WorldCustomizationErrors.WorldInactive));
    }

    [Test]
    public void Execute_ClientContentOutdated_ReturnsClientContentOutdated()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);
        candidate.UnlockedWorlds.Add(new StoredUnlockedWorldRecord { WorldId = "future", UnlockedAtUnixSeconds = 1700000000 });

        // Client content version is 1, but future world needs 2
        var result = WorldSelectionCommand.Execute(candidate, catalog, "future", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.Rejected));
        Assert.That(result.ErrorCode, Is.EqualTo(WorldCustomizationErrors.ClientContentOutdated));
    }

    [Test]
    public void Execute_LockedWorld_ReturnsWorldLocked()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);
        // "nature" is NOT in UnlockedWorlds

        var result = WorldSelectionCommand.Execute(candidate, catalog, "nature", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.Rejected));
        Assert.That(result.ErrorCode, Is.EqualTo(WorldCustomizationErrors.WorldLocked));
    }

    [Test]
    public void Execute_AlreadySelected_ReturnsAlreadySelected()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);
        candidate.SelectedWorldId = "default";

        var result = WorldSelectionCommand.Execute(candidate, catalog, "default", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.AlreadySelected));
        Assert.That(result.HasSelectionChanged, Is.False);
    }

    [Test]
    public void Execute_UnlockedWorld_AppliesSelection()
    {
        var catalog = CreateCatalog();
        var candidate = StoredWorldCustomizationState.CreateDefault(1700000000);
        candidate.UnlockedWorlds.Add(new StoredUnlockedWorldRecord { WorldId = "nature", UnlockedAtUnixSeconds = 1700000000 });

        var result = WorldSelectionCommand.Execute(candidate, catalog, "nature", 1, 1700000050);

        Assert.That(result.Status, Is.EqualTo(SelectWorldStatus.Selected));
        Assert.That(result.HasSelectionChanged, Is.True);
        Assert.That(candidate.SelectedWorldId, Is.EqualTo("nature"));
        Assert.That(candidate.UpdatedAtUnixSeconds, Is.EqualTo(1700000050));
    }
}
