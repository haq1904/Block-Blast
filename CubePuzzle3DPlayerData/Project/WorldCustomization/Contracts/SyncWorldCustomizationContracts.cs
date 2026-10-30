using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Contracts;

public sealed class SyncWorldCustomizationRequest
{
    [JsonPropertyName("protocolVersion")]
    public int ProtocolVersion { get; set; }

    [JsonPropertyName("clientContentVersion")]
    public int ClientContentVersion { get; set; }
}

public sealed class SyncWorldCustomizationResponse
{
    [JsonPropertyName("status")]
    public SyncWorldCustomizationStatus Status { get; set; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("snapshot")]
    public WorldCustomizationSnapshotContract? Snapshot { get; set; }

    public static SyncWorldCustomizationResponse Success(WorldCustomizationSnapshotContract snapshot)
    {
        return new SyncWorldCustomizationResponse
        {
            Status = SyncWorldCustomizationStatus.Success,
            ErrorCode = null,
            Snapshot = snapshot
        };
    }

    public static SyncWorldCustomizationResponse Rejected(string errorCode)
    {
        return new SyncWorldCustomizationResponse
        {
            Status = SyncWorldCustomizationStatus.Rejected,
            ErrorCode = errorCode,
            Snapshot = null
        };
    }

    public static SyncWorldCustomizationResponse RetryableFailure(string errorCode)
    {
        return new SyncWorldCustomizationResponse
        {
            Status = SyncWorldCustomizationStatus.RetryableFailure,
            ErrorCode = errorCode,
            Snapshot = null
        };
    }
}
