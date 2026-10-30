using BlockBlast.Features.CloudServices;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public sealed class WorldCustomizationCloudState
    {
        public CloudSyncState SyncState { get; }
        public WorldCustomizationSnapshot Snapshot { get; }
        public bool HasAuthoritativeSnapshot { get; }
        public bool NeedsSync { get; }
        public long RequiredGameCenterRevision { get; }
        public string ErrorCode { get; }

        public WorldCustomizationCloudState(
            CloudSyncState syncState,
            WorldCustomizationSnapshot snapshot,
            bool hasAuthoritativeSnapshot,
            bool needsSync,
            long requiredGameCenterRevision,
            string errorCode)
        {
            SyncState = syncState;
            Snapshot = snapshot ?? WorldCustomizationSnapshot.Empty;
            HasAuthoritativeSnapshot = hasAuthoritativeSnapshot;
            NeedsSync = needsSync;
            RequiredGameCenterRevision = requiredGameCenterRevision;
            ErrorCode = errorCode;
        }

        public static WorldCustomizationCloudState Unsynced(
            WorldCustomizationSnapshot snapshot = null,
            bool hasAuthoritativeSnapshot = false,
            long requiredGameCenterRevision = 0)
        {
            return new WorldCustomizationCloudState(
                CloudSyncState.Uninitialized,
                snapshot ?? WorldCustomizationSnapshot.Empty,
                hasAuthoritativeSnapshot,
                needsSync: true,
                requiredGameCenterRevision: requiredGameCenterRevision,
                errorCode: null);
        }

        public static WorldCustomizationCloudState Syncing(
            WorldCustomizationSnapshot currentSnapshot,
            bool hasAuthoritativeSnapshot,
            long requiredGameCenterRevision)
        {
            return new WorldCustomizationCloudState(
                CloudSyncState.Synchronizing,
                currentSnapshot ?? WorldCustomizationSnapshot.Empty,
                hasAuthoritativeSnapshot,
                needsSync: false,
                requiredGameCenterRevision: requiredGameCenterRevision,
                errorCode: null);
        }

        public static WorldCustomizationCloudState Synced(
            WorldCustomizationSnapshot snapshot,
            bool needsSync = false,
            long requiredGameCenterRevision = 0)
        {
            return new WorldCustomizationCloudState(
                CloudSyncState.Ready,
                snapshot ?? WorldCustomizationSnapshot.Empty,
                hasAuthoritativeSnapshot: true,
                needsSync: needsSync,
                requiredGameCenterRevision: requiredGameCenterRevision,
                errorCode: null);
        }

        public static WorldCustomizationCloudState Failed(
            WorldCustomizationSnapshot snapshot,
            bool hasAuthoritativeSnapshot,
            string errorCode,
            bool needsSync = true,
            long requiredGameCenterRevision = 0)
        {
            return new WorldCustomizationCloudState(
                CloudSyncState.Error,
                snapshot ?? WorldCustomizationSnapshot.Empty,
                hasAuthoritativeSnapshot: hasAuthoritativeSnapshot,
                needsSync: needsSync,
                requiredGameCenterRevision: requiredGameCenterRevision,
                errorCode: errorCode);
        }
    }
}
