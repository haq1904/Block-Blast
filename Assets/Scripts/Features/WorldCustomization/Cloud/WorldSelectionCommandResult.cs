namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public enum WorldSelectionStatus
    {
        Selected = 0,
        AlreadySelected = 1,
        Conflict = 2,
        Locked = 3,
        Inactive = 4,
        ClientUpdateRequired = 5,
        Failed = 6
    }

    public sealed class WorldSelectionCommandResult
    {
        public WorldSelectionStatus Status { get; }
        public string WorldId { get; }
        public WorldCustomizationSnapshot Snapshot { get; }
        public string ErrorCode { get; }
        public string ErrorMessage { get; }

        public bool IsSuccess => Status == WorldSelectionStatus.Selected || Status == WorldSelectionStatus.AlreadySelected;

        public WorldSelectionCommandResult(
            WorldSelectionStatus status,
            string worldId,
            WorldCustomizationSnapshot snapshot,
            string errorCode = null,
            string errorMessage = null)
        {
            Status = status;
            WorldId = worldId ?? string.Empty;
            Snapshot = snapshot;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }

        public static WorldSelectionCommandResult Selected(string worldId, WorldCustomizationSnapshot snapshot)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.Selected, worldId, snapshot);
        }

        public static WorldSelectionCommandResult AlreadySelected(string worldId, WorldCustomizationSnapshot snapshot)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.AlreadySelected, worldId, snapshot);
        }

        public static WorldSelectionCommandResult Conflict(string worldId, WorldCustomizationSnapshot snapshot, string errorCode, string message)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.Conflict, worldId, snapshot, errorCode, message);
        }

        public static WorldSelectionCommandResult Locked(string worldId, WorldCustomizationSnapshot snapshot, string message = null)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.Locked, worldId, snapshot, "WORLD_LOCKED", message);
        }

        public static WorldSelectionCommandResult Inactive(string worldId, WorldCustomizationSnapshot snapshot, string message = null)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.Inactive, worldId, snapshot, "WORLD_INACTIVE", message);
        }

        public static WorldSelectionCommandResult ClientUpdateRequired(string worldId, WorldCustomizationSnapshot snapshot, string message = null)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.ClientUpdateRequired, worldId, snapshot, "CLIENT_CONTENT_VERSION_MISMATCH", message);
        }

        public static WorldSelectionCommandResult Failed(string worldId, WorldCustomizationSnapshot snapshot, string errorCode, string message)
        {
            return new WorldSelectionCommandResult(WorldSelectionStatus.Failed, worldId, snapshot, errorCode, message);
        }
    }
}
