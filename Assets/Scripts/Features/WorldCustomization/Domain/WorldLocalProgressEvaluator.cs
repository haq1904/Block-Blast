using System;
using BlockBlast.Features.PlayerData;

namespace BlockBlast.Features.WorldCustomization.Domain
{
    /// <summary>
    /// Evaluates player progress metrics from cached/local PlayerStats for all supported WorldProgressSourceIds.
    /// </summary>
    public static class WorldLocalProgressEvaluator
    {
        public static bool TryGetProgressValue(PlayerStats stats, string progressSourceId, out long value)
        {
            value = 0L;
            if (stats == null || string.IsNullOrWhiteSpace(progressSourceId))
            {
                return false;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.BestScore, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.BestScore);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.LifetimeScore, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.TotalScore);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.GamesPlayed, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.GamesPlayed);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.TotalLines, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.TotalLinesCleared);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.TotalBlocks, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.TotalBlocksPlaced);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.BestCombo, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.BestCombo);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.AllClearCount, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.AllClearCount);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.MultiLineClearCount, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.MultiLineClearCount);
                return true;
            }

            if (string.Equals(progressSourceId, WorldProgressSourceIds.MaxSingleClearLines, StringComparison.OrdinalIgnoreCase))
            {
                value = Math.Max(0L, stats.MaxSingleClearLines);
                return true;
            }

            return false;
        }
    }
}
