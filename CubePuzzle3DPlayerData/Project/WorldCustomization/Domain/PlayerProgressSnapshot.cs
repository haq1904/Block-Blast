using System;
using System.Collections.Generic;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public sealed class PlayerProgressSnapshot
{
    public long EvaluatedGameCenterRevision { get; }
    private readonly IReadOnlyDictionary<string, long> _metrics;

    public PlayerProgressSnapshot(long evaluatedGameCenterRevision, IReadOnlyDictionary<string, long> metrics)
    {
        EvaluatedGameCenterRevision = evaluatedGameCenterRevision;
        _metrics = metrics ?? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    }

    public bool TryGetValue(string progressSourceId, out long value)
    {
        if (string.IsNullOrEmpty(progressSourceId))
        {
            value = 0;
            return false;
        }

        return _metrics.TryGetValue(progressSourceId, out value);
    }

    public static PlayerProgressSnapshot CreateZero(long evaluatedGameCenterRevision = 0)
    {
        var metrics = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["player.best_score"] = 0,
            ["player.lifetime_score"] = 0,
            ["player.games_played"] = 0,
            ["player.total_lines"] = 0,
            ["player.total_blocks"] = 0,
            ["player.best_combo"] = 0,
            ["player.all_clear_count"] = 0,
            ["player.multi_line_clear_count"] = 0,
            ["player.max_single_clear_lines"] = 0
        };

        return new PlayerProgressSnapshot(evaluatedGameCenterRevision, metrics);
    }
}
