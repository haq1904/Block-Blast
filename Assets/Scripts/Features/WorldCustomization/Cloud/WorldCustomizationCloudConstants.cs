using BlockBlast.Features.CloudServices;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public static class WorldCustomizationCloudConstants
    {
        public const int ProtocolVersion = 1;
        public const string ProtectedWorldCustomizationKey = "world_customization_v1";
        public const string SnapshotCacheFileName = "world_customization_snapshot_v1.json";
        public const int CacheSchemaVersion = 1;

        public const int MaxRetryAttempts = 3;
        public const int DefaultRetryDelay1Ms = 250;
        public const int DefaultRetryDelay2Ms = 1000;
        public const int MaxRetryAfterCapSeconds = 5;

        public static class ErrorCodes
        {
            public const string Offline = CloudErrorCodes.Offline;
            public const string RateLimited = CloudErrorCodes.RateLimited;
            public const string ServiceUnavailable = CloudErrorCodes.ServiceUnavailable;
            public const string FeatureUnavailable = CloudErrorCodes.FeatureUnavailable;
            public const string Unauthenticated = CloudErrorCodes.Unauthenticated;
            public const string InvalidResponse = CloudErrorCodes.InvalidResponse;
            public const string InvalidPayload = CloudErrorCodes.InvalidPayload;
            public const string ProtocolMismatch = "PROTOCOL_MISMATCH";
            public const string StaleResponse = "STALE_RESPONSE";
            public const string ClientContentVersionMismatch = "CLIENT_CONTENT_VERSION_MISMATCH";
            public const string Cancelled = CloudErrorCodes.Cancelled;
            public const string Unknown = CloudErrorCodes.Unknown;
        }
    }
}
