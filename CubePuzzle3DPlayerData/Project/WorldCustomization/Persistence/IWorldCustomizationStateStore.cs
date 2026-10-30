using System.Threading;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.WorldCustomization.Persistence;

public sealed class WorldCustomizationStateLoadResult
{
    public bool IsSuccess { get; }
    public bool IsMissing { get; }
    public string? ErrorCode { get; }
    public StoredWorldCustomizationState? State { get; }
    public string? WriteLock { get; }

    private WorldCustomizationStateLoadResult(
        bool isSuccess,
        bool isMissing,
        string? errorCode,
        StoredWorldCustomizationState? state,
        string? writeLock)
    {
        IsSuccess = isSuccess;
        IsMissing = isMissing;
        ErrorCode = errorCode;
        State = state;
        WriteLock = writeLock;
    }

    public static WorldCustomizationStateLoadResult Success(StoredWorldCustomizationState state, string? writeLock)
    {
        return new WorldCustomizationStateLoadResult(true, false, null, state, writeLock);
    }

    public static WorldCustomizationStateLoadResult Missing()
    {
        return new WorldCustomizationStateLoadResult(false, true, null, null, null);
    }

    public static WorldCustomizationStateLoadResult Fail(string errorCode)
    {
        return new WorldCustomizationStateLoadResult(false, false, errorCode, null, null);
    }
}

public sealed class WorldCustomizationStateSaveResult
{
    public bool IsSuccess { get; }
    public bool IsConflict { get; }
    public string? ErrorCode { get; }

    private WorldCustomizationStateSaveResult(bool isSuccess, bool isConflict, string? errorCode)
    {
        IsSuccess = isSuccess;
        IsConflict = isConflict;
        ErrorCode = errorCode;
    }

    public static WorldCustomizationStateSaveResult Success()
    {
        return new WorldCustomizationStateSaveResult(true, false, null);
    }

    public static WorldCustomizationStateSaveResult Conflict()
    {
        return new WorldCustomizationStateSaveResult(false, true, WorldCustomizationErrors.WorldStateConflict);
    }

    public static WorldCustomizationStateSaveResult Fail(string errorCode)
    {
        return new WorldCustomizationStateSaveResult(false, false, errorCode);
    }
}

public interface IWorldCustomizationStateStore
{
    Task<WorldCustomizationStateLoadResult> LoadAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        CancellationToken ct = default);

    Task<WorldCustomizationStateSaveResult> SaveAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        StoredWorldCustomizationState state,
        string? writeLock,
        CancellationToken ct = default);
}
