#if UNITY_EDITOR
using System.Collections.Generic;
using Newtonsoft.Json;

namespace BlockBlast.Features.WorldCustomization.Editor
{
    public sealed class WorldCustomizationContentExportPayload
    {
        [JsonProperty("exportSchemaVersion", Order = 1)]
        public int ExportSchemaVersion { get; set; } = 1;

        [JsonProperty("clientContentVersion", Order = 2)]
        public int ClientContentVersion { get; set; } = 1;

        [JsonProperty("worlds", Order = 3)]
        public List<WorldContentExportItemDto> Worlds { get; set; } = new();
    }

    public sealed class WorldCustomizationFinalContentExport
    {
        [JsonProperty("exportSchemaVersion", Order = 1)]
        public int ExportSchemaVersion { get; set; } = 1;

        [JsonProperty("clientContentVersion", Order = 2)]
        public int ClientContentVersion { get; set; } = 1;

        [JsonProperty("contentHash", Order = 3)]
        public string ContentHash { get; set; } = string.Empty;

        [JsonProperty("worlds", Order = 4)]
        public List<WorldContentExportItemDto> Worlds { get; set; } = new();
    }

    public sealed class WorldContentExportItemDto
    {
        [JsonProperty("worldId", Order = 1)]
        public string WorldId { get; set; } = string.Empty;

        [JsonProperty("minimumClientContentVersion", Order = 2)]
        public int MinimumClientContentVersion { get; set; } = 1;

        [JsonProperty("requirements", Order = 3)]
        public List<WorldRequirementExportItemDto> Requirements { get; set; } = new();
    }

    public sealed class WorldRequirementExportItemDto
    {
        [JsonProperty("requirementId", Order = 1)]
        public string RequirementId { get; set; } = string.Empty;

        [JsonProperty("progressSourceId", Order = 2)]
        public string ProgressSourceId { get; set; } = string.Empty;

        [JsonProperty("targetValue", Order = 3)]
        public long TargetValue { get; set; }
    }

    public sealed class WorldCustomizationRolloutExportDto
    {
        [JsonProperty("exportSchemaVersion", Order = 1)]
        public int ExportSchemaVersion { get; set; } = 1;

        [JsonProperty("serverCatalogVersion", Order = 2)]
        public int ServerCatalogVersion { get; set; } = 1;

        [JsonProperty("expectedContentHash", Order = 3)]
        public string ExpectedContentHash { get; set; } = string.Empty;

        [JsonProperty("worlds", Order = 4)]
        public List<WorldRolloutExportItemDto> Worlds { get; set; } = new();
    }

    public sealed class WorldRolloutExportItemDto
    {
        [JsonProperty("worldId", Order = 1)]
        public string WorldId { get; set; } = string.Empty;

        [JsonProperty("isActive", Order = 2)]
        public bool IsActive { get; set; }
    }
}
#endif
