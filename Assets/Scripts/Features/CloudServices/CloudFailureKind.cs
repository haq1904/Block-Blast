namespace BlockBlast.Features.CloudServices
{
    public enum CloudFailureKind
    {
        None,
        Cancelled,
        Offline,
        AuthenticationUnavailable,
        RateLimited,
        ServiceUnavailable,
        InvalidPayload,
        SchemaMismatch,
        InvalidResponse,
        FeatureUnavailable,
        Unknown
    }
}
