namespace CubePuzzle3DPlayerData.WorldCustomization;

public static class WorldCustomizationConstants
{
    public const string ProtectedDataKey = "world_customization_v1";
    public const string SyncFunctionName = "SyncWorldCustomization";
    public const string SelectFunctionName = "SelectWorld";

    public const int CurrentStateSchemaVersion = 1;
    public const int MaxWriteConflictAttempts = 3;
    public const int ConflictRetryDelayMs1 = 50;
    public const int ConflictRetryDelayMs2 = 100;
}
