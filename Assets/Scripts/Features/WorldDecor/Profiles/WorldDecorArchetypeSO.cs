using System;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [Serializable]
    public struct WeightedIdleMotionEntry
    {
        public WorldDecorMotionSO motion;
        [Min(0.01f)] public float weight;
    }

    /// <summary>
    /// Stateless category profile defining ambient idle pool and reaction motions per clear tier.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldDecorArchetype", menuName = "BlockBlast/World Decor/Archetype")]
    public sealed class WorldDecorArchetypeSO : ScriptableObject
    {
        [Header("Identity & Participation")]
        [SerializeField] private WorldDecorCategory _category = WorldDecorCategory.Tree;
        [SerializeField] private bool _participatesInReactions = true;
        [SerializeField] private bool _enableIdleLoop = true;

        [Header("Idle Scheduling")]
        [SerializeField] private Vector2 _initialDelayRange = new Vector2(0.25f, 2.8f);
        [SerializeField] private Vector2 _idleIntervalRange = new Vector2(3.5f, 6.8f);
        [SerializeField] private WeightedIdleMotionEntry[] _weightedIdleMotions = Array.Empty<WeightedIdleMotionEntry>();

        [Header("Reaction Motions by Clear Tier")]
        [SerializeField] private WorldDecorMotionSO _singleLineMotion;
        [SerializeField] private WorldDecorMotionSO _multiClear2Motion;
        [SerializeField] private WorldDecorMotionSO _multiClear3Motion;
        [SerializeField] private WorldDecorMotionSO _megaClear4PlusMotion;
        [SerializeField] private WorldDecorMotionSO _tableClearMotion;
        [SerializeField] private WorldDecorMotionSO _gameOverMotion;

        public WorldDecorCategory Category => _category;
        public bool ParticipatesInReactions => _participatesInReactions;
        public bool EnableIdleLoop => _enableIdleLoop;
        public Vector2 InitialDelayRange => _initialDelayRange;
        public Vector2 IdleIntervalRange => _idleIntervalRange;
        public WeightedIdleMotionEntry[] WeightedIdleMotions => _weightedIdleMotions;

        public void Configure(
            WorldDecorCategory category,
            bool participatesInReactions,
            bool enableIdleLoop,
            Vector2 initialDelayRange,
            Vector2 idleIntervalRange,
            WeightedIdleMotionEntry[] weightedIdleMotions,
            WorldDecorMotionSO singleLineMotion,
            WorldDecorMotionSO multiClear2Motion,
            WorldDecorMotionSO multiClear3Motion,
            WorldDecorMotionSO megaClear4PlusMotion,
            WorldDecorMotionSO tableClearMotion,
            WorldDecorMotionSO gameOverMotion)
        {
            _category = category;
            _participatesInReactions = participatesInReactions;
            _enableIdleLoop = enableIdleLoop;
            _initialDelayRange = initialDelayRange;
            _idleIntervalRange = idleIntervalRange;
            _weightedIdleMotions = weightedIdleMotions ?? Array.Empty<WeightedIdleMotionEntry>();
            _singleLineMotion = singleLineMotion;
            _multiClear2Motion = multiClear2Motion;
            _multiClear3Motion = multiClear3Motion;
            _megaClear4PlusMotion = megaClear4PlusMotion;
            _tableClearMotion = tableClearMotion;
            _gameOverMotion = gameOverMotion;
        }

        public WorldDecorMotionSO PickWeightedIdle(float roll01)
        {
            if (_weightedIdleMotions == null || _weightedIdleMotions.Length == 0)
            {
                return null;
            }

            float totalWeight = 0f;
            WorldDecorMotionSO firstValid = null;
            for (int i = 0; i < _weightedIdleMotions.Length; i++)
            {
                if (_weightedIdleMotions[i].motion != null)
                {
                    firstValid ??= _weightedIdleMotions[i].motion;
                    totalWeight += Mathf.Max(0.01f, _weightedIdleMotions[i].weight);
                }
            }

            if (firstValid == null) return null;

            float threshold = Mathf.Clamp01(roll01) * totalWeight;
            float cumulative = 0f;
            for (int i = 0; i < _weightedIdleMotions.Length; i++)
            {
                WorldDecorMotionSO motion = _weightedIdleMotions[i].motion;
                if (motion == null) continue;

                cumulative += Mathf.Max(0.01f, _weightedIdleMotions[i].weight);
                if (threshold <= cumulative)
                {
                    return motion;
                }
            }

            return firstValid;
        }

        public WorldDecorMotionSO ResolveReactionMotion(WorldReactionTier tier)
        {
            switch (tier)
            {
                case WorldReactionTier.GameOver:
                    return _gameOverMotion ?? _singleLineMotion;
                case WorldReactionTier.TableClear:
                    return _tableClearMotion ?? _megaClear4PlusMotion ?? _multiClear3Motion ?? _multiClear2Motion ?? _singleLineMotion;
                case WorldReactionTier.MegaClear4Plus:
                    return _megaClear4PlusMotion ?? _multiClear3Motion ?? _multiClear2Motion ?? _singleLineMotion;
                case WorldReactionTier.MultiClear3:
                    return _multiClear3Motion ?? _multiClear2Motion ?? _singleLineMotion;
                case WorldReactionTier.MultiClear2:
                    return _multiClear2Motion ?? _singleLineMotion;
                case WorldReactionTier.SingleLine:
                    return _singleLineMotion;
                default:
                    return null;
            }
        }
    }
}
