using System;
using System.Collections.Generic;

namespace BlockBlast.Features.WorldCustomization.Domain
{
    public static class WorldProgressSourceIds
    {
        public const string BestScore = "player.best_score";
        public const string LifetimeScore = "player.lifetime_score";
        public const string GamesPlayed = "player.games_played";
        public const string TotalLines = "player.total_lines";
        public const string TotalBlocks = "player.total_blocks";
        public const string BestCombo = "player.best_combo";
        public const string AllClearCount = "player.all_clear_count";
        public const string MultiLineClearCount = "player.multi_line_clear_count";
        public const string MaxSingleClearLines = "player.max_single_clear_lines";

        public static readonly IReadOnlyList<string> All = new[]
        {
            BestScore,
            LifetimeScore,
            GamesPlayed,
            TotalLines,
            TotalBlocks,
            BestCombo,
            AllClearCount,
            MultiLineClearCount,
            MaxSingleClearLines
        };

        public static bool IsValid(string progressSourceId)
        {
            if (string.IsNullOrEmpty(progressSourceId))
            {
                return false;
            }

            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i], progressSourceId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
