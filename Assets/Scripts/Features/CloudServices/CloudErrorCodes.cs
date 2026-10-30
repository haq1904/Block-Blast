namespace BlockBlast.Features.CloudServices
{
    public static class CloudErrorCodes
    {
        public const string Offline = "OFFLINE";
        public const string RateLimited = "RATE_LIMITED";
        public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
        public const string Unauthenticated = "UNAUTHENTICATED";
        public const string SchemaMismatch = "SCHEMA_MISMATCH";
        public const string InvalidPayload = "INVALID_PAYLOAD";
        public const string InvalidResponse = "INVALID_RESPONSE";
        public const string Cancelled = "CANCELLED";
        public const string FeatureUnavailable = "FEATURE_UNAVAILABLE";
        public const string Unknown = "UNKNOWN";
    }
}
