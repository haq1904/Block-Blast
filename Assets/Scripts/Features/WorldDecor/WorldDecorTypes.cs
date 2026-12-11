using System;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    public enum WorldReactionTier
    {
        None = 0,
        SingleLine = 1,
        MultiClear2 = 2,
        MultiClear3 = 3,
        MegaClear4Plus = 4,
        TableClear = 5,
        GameOver = 6
    }

    public enum WorldDecorCategory
    {
        Tree = 0,
        FlowerFoliage = 1,
        RockProp = 2,
        Cactus = 3,
        Critter = 4,
        CandyProp = 5,
        GemStar = 6,
        CloudPuff = 7,
        HotAirBalloon = 8,
        BoatBuoy = 9,
        ToyVehicle = 10,
        ArenaProp = 11
    }

    /// <summary>
    /// Immutable snapshot of a decor object's canonical resting transform used to prevent tween drift.
    /// </summary>
    public readonly struct WorldDecorRig
    {
        public readonly Transform Target;
        public readonly Vector3 CanonicalLocalPosition;
        public readonly Quaternion CanonicalLocalRotation;
        public readonly Vector3 CanonicalLocalScale;

        public bool IsValid => Target != null;

        public WorldDecorRig(
            Transform target,
            Vector3 canonicalLocalPosition,
            Quaternion canonicalLocalRotation,
            Vector3 canonicalLocalScale)
        {
            Target = target;
            CanonicalLocalPosition = canonicalLocalPosition;
            CanonicalLocalRotation = canonicalLocalRotation;
            CanonicalLocalScale = canonicalLocalScale;
        }
    }

    /// <summary>
    /// Per-dispatch parameters passed to stateless motion strategies without mutating ScriptableObjects.
    /// </summary>
    public readonly struct WorldMotionContext
    {
        public readonly WorldReactionTier Tier;
        public readonly float Intensity;
        public readonly float DurationScale;
        public readonly int Combo;
        public readonly bool IsInStress;
        public readonly Vector3 EpicenterWorldPos;
        public readonly int OrderIndex;
        public readonly int TotalSelected;
        public readonly int RandomSeed;

        public WorldMotionContext(
            WorldReactionTier tier,
            float intensity,
            float durationScale,
            int combo,
            bool isInStress,
            Vector3 epicenterWorldPos,
            int orderIndex,
            int totalSelected,
            int randomSeed)
        {
            Tier = tier;
            Intensity = intensity;
            DurationScale = durationScale;
            Combo = combo;
            IsInStress = isInStress;
            EpicenterWorldPos = epicenterWorldPos;
            OrderIndex = orderIndex;
            TotalSelected = totalSelected;
            RandomSeed = randomSeed;
        }
    }

    [Serializable]
    public struct WorldTierThresholdConfig
    {
        [Min(2)] public int multi2Threshold;
        [Min(2)] public int multi3Threshold;
        [Min(3)] public int mega4PlusThreshold;

        public static WorldTierThresholdConfig Default => new WorldTierThresholdConfig
        {
            multi2Threshold = 2,
            multi3Threshold = 3,
            mega4PlusThreshold = 4
        };
    }

    [Serializable]
    public struct WorldMoodConfig
    {
        [Range(0.25f, 1f)] public float minComboIntervalFactor;
        [Range(0f, 0.25f)] public float comboIntervalStep;
        [Range(1f, 2f)] public float maxComboAmplitudeFactor;
        [Range(0f, 0.25f)] public float comboAmplitudeStep;
        [Range(1f, 3f)] public float stressIntervalMultiplier;
        [Range(0.2f, 1f)] public float stressAmplitudeMultiplier;

        public static WorldMoodConfig Default => new WorldMoodConfig
        {
            minComboIntervalFactor = 0.55f,
            comboIntervalStep = 0.06f,
            maxComboAmplitudeFactor = 1.2f,
            comboAmplitudeStep = 0.03f,
            stressIntervalMultiplier = 1.45f,
            stressAmplitudeMultiplier = 0.7f
        };
    }

    public readonly struct WorldMoodSnapshot
    {
        public readonly int Combo;
        public readonly bool IsInStress;
        public readonly float OccupancyRatio;
        public readonly float IdleIntervalMultiplier;
        public readonly float IdleAmplitudeMultiplier;

        public WorldMoodSnapshot(
            int combo,
            bool isInStress,
            float occupancyRatio,
            float idleIntervalMultiplier,
            float idleAmplitudeMultiplier)
        {
            Combo = combo;
            IsInStress = isInStress;
            OccupancyRatio = occupancyRatio;
            IdleIntervalMultiplier = idleIntervalMultiplier;
            IdleAmplitudeMultiplier = idleAmplitudeMultiplier;
        }
    }

    [Serializable]
    public struct WorldPooledVfxBurstConfig
    {
        public GameObject vfxPrefab;
        public Vector3 offsetFromEpicenter;
        [Min(0f)] public float delaySeconds;
        public bool useBoardCenter;
    }

    public readonly struct WorldActorReactionCommand
    {
        public readonly WorldDecorActorView Actor;
        public readonly WorldDecorMotionSO Motion;
        public readonly float DelaySeconds;
        public readonly WorldMotionContext MotionContext;

        public WorldActorReactionCommand(
            WorldDecorActorView actor,
            WorldDecorMotionSO motion,
            float delaySeconds,
            in WorldMotionContext motionContext)
        {
            Actor = actor;
            Motion = motion;
            DelaySeconds = delaySeconds;
            MotionContext = motionContext;
        }
    }

    public readonly struct WorldReactionWavePayload
    {
        public readonly WorldReactionTier Tier;
        public readonly bool IsPreemption;
        public readonly Vector3 EpicenterWorldPos;
        public readonly Vector3 BoardCenterWorldPos;
        public readonly float Intensity;
        public readonly float DurationScale;
        public readonly int CommandCount;
        public readonly WorldActorReactionCommand[] Commands;
        public readonly WorldAnimationProfileSO Profile;

        public WorldReactionWavePayload(
            WorldReactionTier tier,
            bool isPreemption,
            Vector3 epicenterWorldPos,
            Vector3 boardCenterWorldPos,
            float intensity,
            float durationScale,
            int commandCount,
            WorldActorReactionCommand[] commands,
            WorldAnimationProfileSO profile)
        {
            Tier = tier;
            IsPreemption = isPreemption;
            EpicenterWorldPos = epicenterWorldPos;
            BoardCenterWorldPos = boardCenterWorldPos;
            Intensity = intensity;
            DurationScale = durationScale;
            CommandCount = commandCount;
            Commands = commands;
            Profile = profile;
        }
    }
}
