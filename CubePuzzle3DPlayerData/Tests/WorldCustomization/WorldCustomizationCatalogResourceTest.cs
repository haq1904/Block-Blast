using System.IO;
using System.Reflection;
using System.Text.Json;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldCustomizationCatalogResourceTest
{
    private const string ContentLogicalName = "CubePuzzle3DPlayerData.WorldCustomization.ContentCatalogV1";
    private const string RolloutLogicalName = "CubePuzzle3DPlayerData.WorldCustomization.RolloutCatalogV1";

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Test]
    public void EmbeddedResources_ExistInAssembly()
    {
        var assembly = typeof(WorldCustomizationContentDocument).Assembly;
        string[] resourceNames = assembly.GetManifestResourceNames();

        Assert.That(resourceNames, Does.Contain(ContentLogicalName));
        Assert.That(resourceNames, Does.Contain(RolloutLogicalName));
    }

    [Test]
    public void EmbeddedResources_LoadAndDeserialize_WithMatchingHash()
    {
        var assembly = typeof(WorldCustomizationContentDocument).Assembly;

        using var contentStream = assembly.GetManifestResourceStream(ContentLogicalName);
        Assert.That(contentStream, Is.Not.Null);
        using var contentReader = new StreamReader(contentStream!);
        string contentJson = contentReader.ReadToEnd();
        var contentDoc = JsonSerializer.Deserialize<WorldCustomizationContentDocument>(contentJson, _jsonOptions);

        Assert.That(contentDoc, Is.Not.Null);
        Assert.That(contentDoc!.ExportSchemaVersion, Is.EqualTo(1));
        Assert.That(contentDoc.ClientContentVersion, Is.EqualTo(3));
        Assert.That(string.IsNullOrWhiteSpace(contentDoc.ContentHash), Is.False);
        Assert.That(contentDoc.Worlds.Count, Is.EqualTo(6));

        int totalRequirements = 0;
        foreach (var world in contentDoc.Worlds)
        {
            totalRequirements += world.Requirements.Count;
            if (world.WorldId == "default")
            {
                Assert.That(world.MinimumClientContentVersion, Is.EqualTo(1));
                Assert.That(world.Requirements, Is.Empty);
            }
            else
            {
                Assert.That(world.MinimumClientContentVersion, Is.EqualTo(3));
                Assert.That(world.Requirements, Is.Not.Empty);
            }
        }
        Assert.That(totalRequirements, Is.EqualTo(34));

        Assert.That(contentDoc.Worlds[0].WorldId, Is.EqualTo("candy_grove"));
        Assert.That(contentDoc.Worlds[0].Requirements.Count, Is.EqualTo(7));
        Assert.That(contentDoc.Worlds[1].WorldId, Is.EqualTo("cloud_garden"));
        Assert.That(contentDoc.Worlds[1].Requirements.Count, Is.EqualTo(6));
        Assert.That(contentDoc.Worlds[2].WorldId, Is.EqualTo("default"));
        Assert.That(contentDoc.Worlds[3].WorldId, Is.EqualTo("desert_oasis"));
        Assert.That(contentDoc.Worlds[3].Requirements.Count, Is.EqualTo(5));
        Assert.That(contentDoc.Worlds[4].WorldId, Is.EqualTo("little_harbor"));
        Assert.That(contentDoc.Worlds[4].Requirements.Count, Is.EqualTo(7));
        Assert.That(contentDoc.Worlds[5].WorldId, Is.EqualTo("toy_arena"));
        Assert.That(contentDoc.Worlds[5].Requirements.Count, Is.EqualTo(9));

        using var rolloutStream = assembly.GetManifestResourceStream(RolloutLogicalName);
        Assert.That(rolloutStream, Is.Not.Null);
        using var rolloutReader = new StreamReader(rolloutStream!);
        string rolloutJson = rolloutReader.ReadToEnd();
        var rolloutDoc = JsonSerializer.Deserialize<WorldCustomizationRolloutDocument>(rolloutJson, _jsonOptions);

        Assert.That(rolloutDoc, Is.Not.Null);
        Assert.That(rolloutDoc!.ExportSchemaVersion, Is.EqualTo(1));
        Assert.That(rolloutDoc.ServerCatalogVersion, Is.EqualTo(3));
        Assert.That(rolloutDoc.ExpectedContentHash, Is.EqualTo(contentDoc.ContentHash));
        Assert.That(rolloutDoc.Worlds.Count, Is.EqualTo(6));
        foreach (var rolloutWorld in rolloutDoc.Worlds)
        {
            Assert.That(rolloutWorld.IsActive, Is.True);
        }
    }
}
