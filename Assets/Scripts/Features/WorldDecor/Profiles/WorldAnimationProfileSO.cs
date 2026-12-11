using System;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [Serializable]
    public struct WorldTierDirective
    {
        public WorldReactionTier tier;
        [Min(0f)] public float baseDelay;
        [Range(0f, 1f)] public float participationRatio;
        [Range(0, 64)] public int maxParticipatingActors;
        [Min(0f)] public float cooldownSeconds;
        [Range(0.25f, 2.5f)] public float intensity;
        [Range(0.5f, 2f)] public float durationScale;
        public AudioClip sfxClip;
        [Range(0f, 1f)] public float sfxVolume;
        public WorldPooledVfxBurstConfig[] vfxBursts;

        public static WorldTierDirective CreateFallback(WorldReactionTier tier)
        {
            return new WorldTierDirective
            {
                tier = tier,
                baseDelay = tier == WorldReactionTier.TableClear ? 0.08f : 0.05f,
                participationRatio = tier >= WorldReactionTier.TableClear ? 1f : (tier == WorldReactionTier.SingleLine ? 0.35f : 0.65f),
                maxParticipatingActors = tier >= WorldReactionTier.MegaClear4Plus ? 28 : (tier == WorldReactionTier.SingleLine ? 10 : 18),
                cooldownSeconds = tier == WorldReactionTier.TableClear ? 0.45f : 0.2f,
                intensity = tier >= WorldReactionTier.TableClear ? 1.35f : 1f,
                durationScale = 1f,
                sfxClip = null,
                sfxVolume = 0.6f,
                vfxBursts = Array.Empty<WorldPooledVfxBurstConfig>()
            };
        }
    }

    [Serializable]
    public struct WorldArchetypeOverrideEntry
    {
        public WorldDecorArchetypeSO sourceArchetype;
        public WorldDecorArchetypeSO overrideArchetype;
    }

    /// <summary>
    /// Per-world animation profile configuring tier thresholds, wave stagger strategy,
    /// actor participation budgets, combo/stress mood tuning, and pooled celebration VFX.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldAnimationProfile", menuName = "BlockBlast/World Decor/World Animation Profile")]
    public sealed class WorldAnimationProfileSO : ScriptableObject
    {
        [Header("World Identity & Spatial Bounds")]
        [SerializeField] private string _worldId = "default";
        [SerializeField] private Vector3 _defaultBoardCenter = new Vector3(0f, -1f, 5f);
        [Min(0f)] [SerializeField] private float _maxReactionRadius = 40f;

        [Header("Tier Thresholds & Mood")]
        [SerializeField] private WorldTierThresholdConfig _tierThresholds = WorldTierThresholdConfig.Default;
        [SerializeField] private WorldMoodConfig _moodConfig = WorldMoodConfig.Default;

        [Header("Stagger Strategies")]
        [SerializeField] private WorldStaggerSO _defaultStagger;
        [SerializeField] private WorldStaggerSO _tableClearStagger;

        [Header("Per-Tier Directives & Archetype Overrides")]
        [SerializeField] private WorldTierDirective[] _tierDirectives = Array.Empty<WorldTierDirective>();
        [SerializeField] private WorldArchetypeOverrideEntry[] _archetypeOverrides = Array.Empty<WorldArchetypeOverrideEntry>();

        public string WorldId => _worldId;
        public Vector3 DefaultBoardCenter => _defaultBoardCenter;
        public float MaxReactionRadius => _maxReactionRadius;
        public ref readonly WorldTierThresholdConfig TierThresholds => ref _tierThresholds;
        public ref readonly WorldMoodConfig MoodConfig => ref _moodConfig;
        public WorldTierDirective[] TierDirectives => _tierDirectives;

        public void Configure(
            string worldId,
            Vector3 defaultBoardCenter,
            float maxReactionRadius,
            WorldTierThresholdConfig tierThresholds,
            WorldMoodConfig moodConfig,
            WorldStaggerSO defaultStagger,
            WorldStaggerSO tableClearStagger,
            WorldTierDirective[] tierDirectives,
            WorldArchetypeOverrideEntry[] archetypeOverrides = null)
        {
            _worldId = worldId ?? string.Empty;
            _defaultBoardCenter = defaultBoardCenter;
            _maxReactionRadius = Mathf.Max(0f, maxReactionRadius);
            _tierThresholds = tierThresholds;
            _moodConfig = moodConfig;
            _defaultStagger = defaultStagger;
            _tableClearStagger = tableClearStagger;
            _tierDirectives = tierDirectives ?? Array.Empty<WorldTierDirective>();
            _archetypeOverrides = archetypeOverrides ?? Array.Empty<WorldArchetypeOverrideEntry>();
        }

        public WorldStaggerSO GetStaggerForTier(WorldReactionTier tier)
        {
            if (tier == WorldReactionTier.TableClear && _tableClearStagger != null)
            {
                return _tableClearStagger;
            }

            return _defaultStagger;
        }

        public WorldDecorArchetypeSO ResolveArchetype(WorldDecorArchetypeSO source)
        {
            if (source == null || _archetypeOverrides == null)
            {
                return source;
            }

            for (int i = 0; i < _archetypeOverrides.Length; i++)
            {
                if (_archetypeOverrides[i].sourceArchetype == source && _archetypeOverrides[i].overrideArchetype != null)
                {
                    return _archetypeOverrides[i].overrideArchetype;
                }
            }

            return source;
        }

        public WorldTierDirective GetDirective(WorldReactionTier tier)
        {
            if (_tierDirectives != null)
            {
                for (int i = 0; i < _tierDirectives.Length; i++)
                {
                    if (_tierDirectives[i].tier == tier)
                    {
                        return _tierDirectives[i];
                    }
                }
            }

            return WorldTierDirective.CreateFallback(tier);
        }
    }
}
