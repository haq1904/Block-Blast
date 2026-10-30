using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Config;

public sealed class WorldCustomizationContentDocument
{
    [JsonPropertyName("exportSchemaVersion")]
    public int ExportSchemaVersion { get; set; }

    [JsonPropertyName("clientContentVersion")]
    public int ClientContentVersion { get; set; }

    [JsonPropertyName("contentHash")]
    public string ContentHash { get; set; } = string.Empty;

    [JsonPropertyName("worlds")]
    public List<WorldContentExportItem> Worlds { get; set; } = new();
}

public sealed class WorldContentExportItem
{
    [JsonPropertyName("worldId")]
    public string WorldId { get; set; } = string.Empty;

    [JsonPropertyName("minimumClientContentVersion")]
    public int MinimumClientContentVersion { get; set; }

    [JsonPropertyName("requirements")]
    public List<WorldRequirementExportItem> Requirements { get; set; } = new();
}

public sealed class WorldRequirementExportItem
{
    [JsonPropertyName("requirementId")]
    public string RequirementId { get; set; } = string.Empty;

    [JsonPropertyName("progressSourceId")]
    public string ProgressSourceId { get; set; } = string.Empty;

    [JsonPropertyName("targetValue")]
    public long TargetValue { get; set; }
}

public sealed class WorldCustomizationRolloutDocument
{
    [JsonPropertyName("exportSchemaVersion")]
    public int ExportSchemaVersion { get; set; }

    [JsonPropertyName("serverCatalogVersion")]
    public int ServerCatalogVersion { get; set; }

    [JsonPropertyName("expectedContentHash")]
    public string ExpectedContentHash { get; set; } = string.Empty;

    [JsonPropertyName("worlds")]
    public List<WorldRolloutExportItem> Worlds { get; set; } = new();
}

public sealed class WorldRolloutExportItem
{
    [JsonPropertyName("worldId")]
    public string WorldId { get; set; } = string.Empty;

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }
}

public sealed class WorldCustomizationServerCatalog
{
    public int ServerCatalogVersion { get; }
    public int ClientContentVersion { get; }
    public string ContentHash { get; }
    public IReadOnlyDictionary<string, WorldCustomizationServerDefinition> Worlds { get; }

    public WorldCustomizationServerCatalog(
        int serverCatalogVersion,
        int clientContentVersion,
        string contentHash,
        IReadOnlyDictionary<string, WorldCustomizationServerDefinition> worlds)
    {
        ServerCatalogVersion = serverCatalogVersion;
        ClientContentVersion = clientContentVersion;
        ContentHash = contentHash;
        Worlds = worlds;
    }
}

public sealed class WorldCustomizationServerDefinition
{
    public string WorldId { get; }
    public int MinimumClientContentVersion { get; }
    public bool IsActive { get; }
    public IReadOnlyList<WorldCustomizationServerRequirement> Requirements { get; }

    public WorldCustomizationServerDefinition(
        string worldId,
        int minimumClientContentVersion,
        bool isActive,
        IReadOnlyList<WorldCustomizationServerRequirement> requirements)
    {
        WorldId = worldId;
        MinimumClientContentVersion = minimumClientContentVersion;
        IsActive = isActive;
        Requirements = requirements;
    }
}

public sealed class WorldCustomizationServerRequirement
{
    public string RequirementId { get; }
    public string ProgressSourceId { get; }
    public long TargetValue { get; }

    public WorldCustomizationServerRequirement(
        string requirementId,
        string progressSourceId,
        long targetValue)
    {
        RequirementId = requirementId;
        ProgressSourceId = progressSourceId;
        TargetValue = targetValue;
    }
}
