namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public interface IWorldCustomizationClientMetadataProvider
    {
        int ProtocolVersion { get; }
        int ClientContentVersion { get; }
        string ClientAppVersion { get; }
    }
}
