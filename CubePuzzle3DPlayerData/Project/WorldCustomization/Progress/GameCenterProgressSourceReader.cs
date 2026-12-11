using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.Persistence;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.WorldCustomization.Progress;

public sealed class GameCenterProgressSourceReader : IPlayerProgressSourceReader
{
    private readonly IPlayerSnapshotStore _snapshotStore;

    public GameCenterProgressSourceReader(IPlayerSnapshotStore snapshotStore)
    {
        _snapshotStore = snapshotStore ?? throw new ArgumentNullException(nameof(snapshotStore));
    }

    public async Task<PlayerProgressReadResult> ReadAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        CancellationToken ct = default)
    {
        var loadResult = await _snapshotStore.LoadAsync(context, gameApiClient, ct);

        if (!loadResult.IsSuccess)
        {
            if (loadResult.IsMissing)
            {
                return PlayerProgressReadResult.Success(PlayerProgressSnapshot.CreateZero(0));
            }

            string errorCode = loadResult.ErrorCode switch
            {
                PlayerDataConstants.FailureCodes.ServerDataCorrupt => WorldCustomizationErrors.GameCenterDataCorrupt,
                PlayerDataConstants.FailureCodes.ServerSchemaUnsupported => WorldCustomizationErrors.GameCenterDataCorrupt,
                _ => WorldCustomizationErrors.ServiceUnavailable
            };

            return PlayerProgressReadResult.Fail(errorCode);
        }

        var storedSnapshot = loadResult.Snapshot;
        if (storedSnapshot == null || storedSnapshot.LifetimeStats == null)
        {
            return PlayerProgressReadResult.Success(PlayerProgressSnapshot.CreateZero(0));
        }

        var lifetime = storedSnapshot.LifetimeStats;
        var metrics = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["player.games_played"] = lifetime.GamesPlayed,
            ["player.lifetime_score"] = lifetime.TotalScore,
            ["player.best_score"] = checked((long)lifetime.BestScore),
            ["player.total_lines"] = lifetime.TotalLinesCleared,
            ["player.total_blocks"] = lifetime.TotalBlocksPlaced,
            ["player.best_combo"] = checked((long)lifetime.BestCombo),
            ["player.all_clear_count"] = lifetime.AllClearCount,
            ["player.multi_line_clear_count"] = lifetime.MultiLineClearCount,
            ["player.max_single_clear_lines"] = checked((long)lifetime.MaxSingleClearLines)
        };

        var snapshot = new PlayerProgressSnapshot(storedSnapshot.Revision, metrics);
        return PlayerProgressReadResult.Success(snapshot);
    }
}
