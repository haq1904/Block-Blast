using System.Threading;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.WorldCustomization.Progress;

public sealed class PlayerProgressReadResult
{
    public bool IsSuccess { get; }
    public string? ErrorCode { get; }
    public PlayerProgressSnapshot Snapshot { get; }

    private PlayerProgressReadResult(bool isSuccess, string? errorCode, PlayerProgressSnapshot snapshot)
    {
        IsSuccess = isSuccess;
        ErrorCode = errorCode;
        Snapshot = snapshot;
    }

    public static PlayerProgressReadResult Success(PlayerProgressSnapshot snapshot)
    {
        return new PlayerProgressReadResult(true, null, snapshot);
    }

    public static PlayerProgressReadResult Fail(string errorCode)
    {
        return new PlayerProgressReadResult(false, errorCode, PlayerProgressSnapshot.CreateZero());
    }
}

public interface IPlayerProgressSourceReader
{
    Task<PlayerProgressReadResult> ReadAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        CancellationToken ct = default);
}
