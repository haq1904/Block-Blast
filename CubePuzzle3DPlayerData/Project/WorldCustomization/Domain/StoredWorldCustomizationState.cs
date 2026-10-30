using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public sealed class StoredWorldCustomizationState
{
    [JsonPropertyName("stateSchemaVersion")]
    public int StateSchemaVersion { get; set; } = 1;

    [JsonPropertyName("revision")]
    public long Revision { get; set; } = 1;

    [JsonPropertyName("lastEvaluatedServerCatalogVersion")]
    public int LastEvaluatedServerCatalogVersion { get; set; } = 1;

    [JsonPropertyName("selectedWorldId")]
    public string SelectedWorldId { get; set; } = "default";

    [JsonPropertyName("createdAtUnixSeconds")]
    public long CreatedAtUnixSeconds { get; set; }

    [JsonPropertyName("updatedAtUnixSeconds")]
    public long UpdatedAtUnixSeconds { get; set; }

    [JsonPropertyName("unlockedWorlds")]
    public List<StoredUnlockedWorldRecord> UnlockedWorlds { get; set; } = new();

    public static StoredWorldCustomizationState CreateDefault(long nowUnixSeconds, int serverCatalogVersion = 1)
    {
        return new StoredWorldCustomizationState
        {
            StateSchemaVersion = 1,
            Revision = 1,
            LastEvaluatedServerCatalogVersion = serverCatalogVersion,
            SelectedWorldId = "default",
            CreatedAtUnixSeconds = nowUnixSeconds,
            UpdatedAtUnixSeconds = nowUnixSeconds,
            UnlockedWorlds = new List<StoredUnlockedWorldRecord>
            {
                new()
                {
                    WorldId = "default",
                    UnlockedAtUnixSeconds = nowUnixSeconds
                }
            }
        };
    }

    public StoredWorldCustomizationState Clone()
    {
        var copy = new StoredWorldCustomizationState
        {
            StateSchemaVersion = StateSchemaVersion,
            Revision = Revision,
            LastEvaluatedServerCatalogVersion = LastEvaluatedServerCatalogVersion,
            SelectedWorldId = SelectedWorldId,
            CreatedAtUnixSeconds = CreatedAtUnixSeconds,
            UpdatedAtUnixSeconds = UpdatedAtUnixSeconds,
            UnlockedWorlds = new List<StoredUnlockedWorldRecord>(UnlockedWorlds.Count)
        };

        for (int i = 0; i < UnlockedWorlds.Count; i++)
        {
            copy.UnlockedWorlds.Add(new StoredUnlockedWorldRecord
            {
                WorldId = UnlockedWorlds[i].WorldId,
                UnlockedAtUnixSeconds = UnlockedWorlds[i].UnlockedAtUnixSeconds
            });
        }

        return copy;
    }
}

public sealed class StoredUnlockedWorldRecord
{
    [JsonPropertyName("worldId")]
    public string WorldId { get; set; } = string.Empty;

    [JsonPropertyName("unlockedAtUnixSeconds")]
    public long UnlockedAtUnixSeconds { get; set; }
}
