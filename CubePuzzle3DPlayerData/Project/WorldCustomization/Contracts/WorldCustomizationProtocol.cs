using System.Text.Json.Serialization;

namespace CubePuzzle3DPlayerData.WorldCustomization.Contracts;

public static class WorldCustomizationProtocol
{
    public const int ProtocolVersion = 1;
    public const int ExportSchemaVersion = 1;
    public const int StateSchemaVersion = 1;
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SyncWorldCustomizationStatus
{
    Success,
    Rejected,
    RetryableFailure
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SelectWorldStatus
{
    Selected,
    AlreadySelected,
    Conflict,
    Rejected,
    RetryableFailure
}

public static class WorldCustomizationErrors
{
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string UnsupportedProtocol = "UNSUPPORTED_PROTOCOL";
    public const string ClientContentOutdated = "CLIENT_CONTENT_OUTDATED";
    public const string WorldUnknown = "WORLD_UNKNOWN";
    public const string WorldInactive = "WORLD_INACTIVE";
    public const string WorldLocked = "WORLD_LOCKED";
    public const string WorldStateConflict = "WORLD_STATE_CONFLICT";
    public const string GameCenterDataCorrupt = "GAME_CENTER_DATA_CORRUPT";
    public const string WorldStateCorrupt = "WORLD_STATE_CORRUPT";
    public const string WorldStateSchemaUnsupported = "WORLD_STATE_SCHEMA_UNSUPPORTED";
    public const string ServerCatalogInvalid = "SERVER_CATALOG_INVALID";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
    public const string WriteConflictRetryExhausted = "WRITE_CONFLICT_RETRY_EXHAUSTED";
}
