using System;

namespace BlockBlast.Features.PlayerData
{
    public sealed class PlayerStats
    {
        public long GamesPlayed { get; }
        public long TotalScore { get; }
        public int BestScore { get; }
        public long TotalLinesCleared { get; }
        public long TotalBlocksPlaced { get; }
        public int BestCombo { get; }
        public long PersonalBestBreakCount { get; }
        public long AllClearCount { get; }
        public long MultiLineClearCount { get; }
        public int MaxSingleClearLines { get; }

        public PlayerStats(
            long gamesPlayed,
            long totalScore,
            int bestScore,
            long totalLinesCleared,
            long totalBlocksPlaced,
            int bestCombo,
            long personalBestBreakCount,
            long allClearCount = 0L,
            long multiLineClearCount = 0L,
            int maxSingleClearLines = 0)
        {
            GamesPlayed = Math.Max(0L, gamesPlayed);
            TotalScore = Math.Max(0L, totalScore);
            BestScore = Math.Max(0, bestScore);
            TotalLinesCleared = Math.Max(0L, totalLinesCleared);
            TotalBlocksPlaced = Math.Max(0L, totalBlocksPlaced);
            BestCombo = Math.Max(0, bestCombo);
            PersonalBestBreakCount = Math.Max(0L, personalBestBreakCount);
            AllClearCount = Math.Max(0L, allClearCount);
            MultiLineClearCount = Math.Max(0L, multiLineClearCount);
            MaxSingleClearLines = Math.Max(0, maxSingleClearLines);
        }
    }
}
