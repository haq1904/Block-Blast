using System;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Pure C# domain model governing line-clear tier escalation, reaction preemption,
    /// anti-spam cooldown windows, and combo/stress ambient mood multipliers.
    /// </summary>
    public sealed class WorldReactionModel
    {
        public int CurrentCombo { get; private set; }
        public bool IsInStress { get; private set; }
        public float OccupancyRatio { get; private set; }
        public WorldReactionTier ActiveTier { get; private set; }
        public float ActiveCooldownEndTime { get; private set; } = float.NegativeInfinity;

        public WorldReactionTier EvaluateLineClearTier(int totalLinesCleared, in WorldTierThresholdConfig thresholds)
        {
            if (totalLinesCleared <= 0)
            {
                return WorldReactionTier.None;
            }

            int m2 = Mathf.Max(2, thresholds.multi2Threshold);
            int m3 = Mathf.Max(m2, thresholds.multi3Threshold);
            int m4 = Mathf.Max(m3, thresholds.mega4PlusThreshold);

            if (totalLinesCleared < m2)
            {
                return WorldReactionTier.SingleLine;
            }

            if (totalLinesCleared < m3)
            {
                return WorldReactionTier.MultiClear2;
            }

            if (totalLinesCleared < m4)
            {
                return WorldReactionTier.MultiClear3;
            }

            return WorldReactionTier.MegaClear4Plus;
        }

        public bool TryAcquireReactionWindow(
            WorldReactionTier candidateTier,
            float nowSeconds,
            float cooldownSeconds,
            out bool isPreemption)
        {
            if (candidateTier == WorldReactionTier.None)
            {
                isPreemption = false;
                return false;
            }

            float sanitizedCooldown = Mathf.Max(0f, cooldownSeconds);

            if (nowSeconds < ActiveCooldownEndTime)
            {
                if (candidateTier > ActiveTier)
                {
                    isPreemption = true;
                    ActiveTier = candidateTier;
                    ActiveCooldownEndTime = nowSeconds + sanitizedCooldown;
                    return true;
                }

                isPreemption = false;
                return false;
            }

            isPreemption = false;
            ActiveTier = candidateTier;
            ActiveCooldownEndTime = nowSeconds + sanitizedCooldown;
            return true;
        }

        public WorldMoodSnapshot SetCombo(int combo, in WorldMoodConfig config)
        {
            CurrentCombo = Mathf.Max(0, combo);
            return GetMoodSnapshot(in config);
        }

        public WorldMoodSnapshot SetStress(bool isInStress, float occupancyRatio, in WorldMoodConfig config)
        {
            IsInStress = isInStress;
            OccupancyRatio = Mathf.Clamp01(occupancyRatio);
            return GetMoodSnapshot(in config);
        }

        public WorldMoodSnapshot GetMoodSnapshot(in WorldMoodConfig config)
        {
            float minInterval = config.minComboIntervalFactor > 0f ? config.minComboIntervalFactor : 0.55f;
            float maxAmp = config.maxComboAmplitudeFactor >= 1f ? config.maxComboAmplitudeFactor : 1.2f;
            float stressInterval = config.stressIntervalMultiplier >= 1f ? config.stressIntervalMultiplier : 1.45f;
            float stressAmp = config.stressAmplitudeMultiplier > 0f ? config.stressAmplitudeMultiplier : 0.7f;

            float intervalFactor = Mathf.Max(minInterval, 1f - CurrentCombo * Mathf.Max(0f, config.comboIntervalStep));
            float amplitudeFactor = Mathf.Min(maxAmp, 1f + CurrentCombo * Mathf.Max(0f, config.comboAmplitudeStep));

            if (IsInStress)
            {
                intervalFactor *= stressInterval;
                amplitudeFactor *= stressAmp;
            }

            return new WorldMoodSnapshot(CurrentCombo, IsInStress, OccupancyRatio, intervalFactor, amplitudeFactor);
        }

        public void Reset()
        {
            CurrentCombo = 0;
            IsInStress = false;
            OccupancyRatio = 0f;
            ActiveTier = WorldReactionTier.None;
            ActiveCooldownEndTime = float.NegativeInfinity;
        }
    }
}
