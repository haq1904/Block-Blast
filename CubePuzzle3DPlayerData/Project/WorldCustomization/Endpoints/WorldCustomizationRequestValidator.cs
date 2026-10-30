using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.WorldCustomization.Endpoints;

public static class WorldCustomizationRequestValidator
{
    public static (bool IsValid, string? ErrorCode) ValidateSync(
        IExecutionContext? context,
        SyncWorldCustomizationRequest? request)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return (false, WorldCustomizationErrors.Unauthenticated);
        }

        if (request == null)
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        if (request.ProtocolVersion != WorldCustomizationProtocol.ProtocolVersion)
        {
            return (false, WorldCustomizationErrors.UnsupportedProtocol);
        }

        if (request.ClientContentVersion < 1)
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        return (true, null);
    }

    public static (bool IsValid, string? ErrorCode) ValidateSelect(
        IExecutionContext? context,
        SelectWorldRequest? request)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return (false, WorldCustomizationErrors.Unauthenticated);
        }

        if (request == null)
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        if (request.ProtocolVersion != WorldCustomizationProtocol.ProtocolVersion)
        {
            return (false, WorldCustomizationErrors.UnsupportedProtocol);
        }

        if (request.ClientContentVersion < 1)
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        if (request.ExpectedWorldStateRevision < 0)
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        if (string.IsNullOrWhiteSpace(request.WorldId))
        {
            return (false, WorldCustomizationErrors.InvalidRequest);
        }

        return (true, null);
    }
}
