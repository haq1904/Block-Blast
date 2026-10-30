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

        public static readonly IReadOnlyList<string> All = new[]
        {
            BestScore,
            LifetimeScore,
            GamesPlayed,
            TotalLines,
            TotalBlocks,
            BestCombo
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
