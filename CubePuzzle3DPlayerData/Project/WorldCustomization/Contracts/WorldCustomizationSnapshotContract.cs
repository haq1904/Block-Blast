using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Contracts;

public sealed class WorldCustomizationSnapshotContract
{
    [JsonPropertyName("protocolVersion")]
    public int ProtocolVersion { get; set; }

    [JsonPropertyName("serverCatalogVersion")]
    public int ServerCatalogVersion { get; set; }

    [JsonPropertyName("worldStateRevision")]
    public long WorldStateRevision { get; set; }

    [JsonPropertyName("evaluatedGameCenterRevision")]
    public long EvaluatedGameCenterRevision { get; set; }

    [JsonPropertyName("selectedWorldId")]
    public string SelectedWorldId { get; set; } = string.Empty;

    [JsonPropertyName("evaluatedAtUnixSeconds")]
    public long EvaluatedAtUnixSeconds { get; set; }

    [JsonPropertyName("worlds")]
    public List<WorldItemContract> Worlds { get; set; } = new();
}

public sealed class WorldItemContract
{
    [JsonPropertyName("worldId")]
    public string WorldId { get; set; } = string.Empty;

    [JsonPropertyName("minimumClientContentVersion")]
    public int MinimumClientContentVersion { get; set; }

    [JsonPropertyName("isUnlocked")]
    public bool IsUnlocked { get; set; }

    [JsonPropertyName("requirements")]
    public List<WorldRequirementItemContract> Requirements { get; set; } = new();
}

public sealed class WorldRequirementItemContract
{
    [JsonPropertyName("requirementId")]
    public string RequirementId { get; set; } = string.Empty;

    [JsonPropertyName("currentValue")]
    public long CurrentValue { get; set; }

    [JsonPropertyName("targetValue")]
    public long TargetValue { get; set; }

    [JsonPropertyName("isCompleted")]
    public bool IsCompleted { get; set; }
}
