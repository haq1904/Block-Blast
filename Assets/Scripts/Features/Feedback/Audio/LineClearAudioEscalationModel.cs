using System;

namespace BlockBlast.Features.Feedback.Audio
{
    /// <summary>
    /// Resolved single-shot audio cue for one line-clear wave (Option 1A).
    /// </summary>
    public readonly struct LineClearAudioCue
    {
        public readonly bool ShouldPlay;
        public readonly int TierIndex;
        public readonly bool IsAllClear;

        public LineClearAudioCue(bool shouldPlay, int tierIndex, bool isAllClear)
        {
            ShouldPlay = shouldPlay;
            TierIndex = tierIndex;
            IsAllClear = isAllClear;
        }
    }

    /// <summary>
    /// Pure C# domain model tracking consecutive line-clear streak escalation,
    /// multi-line bonus steps, and grace-turn reset behavior.
    /// </summary>
    public sealed class LineClearAudioEscalationModel
    {
        public int CurrentStreakIndex { get; private set; } = -1;
        public int GraceTurnsRemaining { get; private set; }

        public LineClearAudioCue RecordPlacement(
            int totalLinesCleared,
            bool isAllClear,
            int graceTurns,
            int multiLineBonusPerExtraLine,
            int tierCount)
        {
            int safeGraceTurns = Math.Max(1, graceTurns);
            int safeMultiBonus = Math.Max(0, multiLineBonusPerExtraLine);

            if (totalLinesCleared <= 0)
            {
                if (CurrentStreakIndex >= 0)
                {
                    GraceTurnsRemaining--;
                    if (GraceTurnsRemaining <= 0)
                    {
                        Reset();
                    }
                }

                return new LineClearAudioCue(false, -1, false);
            }

            int maxTier = tierCount > 0 ? tierCount - 1 : int.MaxValue;
            CurrentStreakIndex = Math.Min(CurrentStreakIndex + 1, maxTier);
            GraceTurnsRemaining = safeGraceTurns;

            int bonusSteps = Math.Max(0, totalLinesCleared - 1) * safeMultiBonus;
            int resolvedTier = Math.Min(CurrentStreakIndex + bonusSteps, maxTier);
            return new LineClearAudioCue(true, resolvedTier, isAllClear);
        }

        public void Reset()
        {
            CurrentStreakIndex = -1;
            GraceTurnsRemaining = 0;
        }
    }
}
