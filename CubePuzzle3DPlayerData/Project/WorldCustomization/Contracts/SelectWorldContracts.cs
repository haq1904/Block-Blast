using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Contracts;

public sealed class SelectWorldRequest
{
    [JsonPropertyName("protocolVersion")]
    public int ProtocolVersion { get; set; }

    [JsonPropertyName("clientContentVersion")]
    public int ClientContentVersion { get; set; }

    [JsonPropertyName("worldId")]
    public string WorldId { get; set; } = string.Empty;

    [JsonPropertyName("expectedWorldStateRevision")]
    public long ExpectedWorldStateRevision { get; set; }
}

public sealed class SelectWorldResponse
{
    [JsonPropertyName("status")]
    public SelectWorldStatus Status { get; set; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("snapshot")]
    public WorldCustomizationSnapshotContract? Snapshot { get; set; }

    public static SelectWorldResponse Selected(WorldCustomizationSnapshotContract snapshot)
    {
        return new SelectWorldResponse
        {
            Status = SelectWorldStatus.Selected,
            ErrorCode = null,
            Snapshot = snapshot
        };
    }

    public static SelectWorldResponse AlreadySelected(WorldCustomizationSnapshotContract snapshot)
    {
        return new SelectWorldResponse
        {
            Status = SelectWorldStatus.AlreadySelected,
            ErrorCode = null,
            Snapshot = snapshot
        };
    }

    public static SelectWorldResponse Conflict(WorldCustomizationSnapshotContract snapshot)
    {
        return new SelectWorldResponse
        {
            Status = SelectWorldStatus.Conflict,
            ErrorCode = WorldCustomizationErrors.WorldStateConflict,
            Snapshot = snapshot
        };
    }

    public static SelectWorldResponse Rejected(string errorCode, WorldCustomizationSnapshotContract? snapshot = null)
    {
        return new SelectWorldResponse
        {
            Status = SelectWorldStatus.Rejected,
            ErrorCode = errorCode,
            Snapshot = snapshot
        };
    }

    public static SelectWorldResponse RetryableFailure(string errorCode)
    {
        return new SelectWorldResponse
        {
            Status = SelectWorldStatus.RetryableFailure,
            ErrorCode = errorCode,
            Snapshot = null
        };
    }
}
