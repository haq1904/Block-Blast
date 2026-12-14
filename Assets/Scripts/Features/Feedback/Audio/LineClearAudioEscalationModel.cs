using System;

namespace BlockBlast.Features.Feedback.Audio
{
    /// <summary>
    /// Resolved single-shot audio cue for one line-clear wave.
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
    /// Pure C# domain model tracking strict back-to-back line-clear streak escalation:
    /// every consecutive clearing placement advances exactly +1 tier regardless of line count,
    /// any single non-clearing placement immediately resets to Tier 1, and All Clear resolves to top tier.
    /// </summary>
    public sealed class LineClearAudioEscalationModel
    {
        public int CurrentStreakIndex { get; private set; } = -1;

        public LineClearAudioCue RecordPlacement(int totalLinesCleared, bool isAllClear, int tierCount)
        {
            if (totalLinesCleared <= 0)
            {
                Reset();
                return new LineClearAudioCue(false, -1, false);
            }

            int maxTier = tierCount > 0 ? tierCount - 1 : int.MaxValue;
            CurrentStreakIndex = Math.Min(CurrentStreakIndex + 1, maxTier);
            int resolvedTier = isAllClear && tierCount > 0 ? maxTier : CurrentStreakIndex;
            return new LineClearAudioCue(true, resolvedTier, isAllClear);
        }

        public void Reset()
        {
            CurrentStreakIndex = -1;
        }
    }
}
