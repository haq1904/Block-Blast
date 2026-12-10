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
        Assert.That(contentDoc.ClientContentVersion, Is.EqualTo(2));
        Assert.That(string.IsNullOrWhiteSpace(contentDoc.ContentHash), Is.False);
        Assert.That(contentDoc.Worlds.Count, Is.EqualTo(2));
        Assert.That(contentDoc.Worlds[0].WorldId, Is.EqualTo("default"));
        Assert.That(contentDoc.Worlds[0].MinimumClientContentVersion, Is.EqualTo(1));
        Assert.That(contentDoc.Worlds[0].Requirements, Is.Empty);
        Assert.That(contentDoc.Worlds[1].WorldId, Is.EqualTo("desert_oasis"));
        Assert.That(contentDoc.Worlds[1].MinimumClientContentVersion, Is.EqualTo(2));
        Assert.That(contentDoc.Worlds[1].Requirements, Is.Empty);

        using var rolloutStream = assembly.GetManifestResourceStream(RolloutLogicalName);
        Assert.That(rolloutStream, Is.Not.Null);
        using var rolloutReader = new StreamReader(rolloutStream!);
        string rolloutJson = rolloutReader.ReadToEnd();
        var rolloutDoc = JsonSerializer.Deserialize<WorldCustomizationRolloutDocument>(rolloutJson, _jsonOptions);

        Assert.That(rolloutDoc, Is.Not.Null);
        Assert.That(rolloutDoc!.ExportSchemaVersion, Is.EqualTo(1));
        Assert.That(rolloutDoc.ServerCatalogVersion, Is.EqualTo(2));
        Assert.That(rolloutDoc.ExpectedContentHash, Is.EqualTo(contentDoc.ContentHash));
        Assert.That(rolloutDoc.Worlds.Count, Is.EqualTo(2));
        Assert.That(rolloutDoc.Worlds[0].WorldId, Is.EqualTo("default"));
        Assert.That(rolloutDoc.Worlds[0].IsActive, Is.True);
        Assert.That(rolloutDoc.Worlds[1].WorldId, Is.EqualTo("desert_oasis"));
        Assert.That(rolloutDoc.Worlds[1].IsActive, Is.True);
    }
}
