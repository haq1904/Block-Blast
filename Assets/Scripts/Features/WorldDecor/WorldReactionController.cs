using System;
using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Controller implementing IWorldGameplayReactor for world decor reactions.
    /// Evaluates reaction priority via WorldReactionModel, selects and orders actors
    /// in pre-allocated buffers (0 B GC), and emits pure C# events to WorldReactionView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldReactionController : MonoBehaviour, IWorldGameplayReactor
    {
        private struct ActorCandidate
        {
            public WorldDecorActorView Actor;
            public WorldDecorMotionSO Motion;
            public float SqrDistance;
            public int Seed;
        }

        [Header("World Profile & Hub View")]
        [Tooltip("Animation profile governing tier thresholds, staggers, actor budgets, and VFX bursts.")]
        [SerializeField] private WorldAnimationProfileSO _profile;

        [Tooltip("Hub view managing active WorldDecorActorView instances and global VFX playback.")]
        [SerializeField] private WorldReactionView _reactionView;

        private readonly WorldReactionModel _model = new();
        private readonly ActorCandidate[] _candidateBuffer = new ActorCandidate[128];
        private readonly WorldActorReactionCommand[] _commandBuffer = new WorldActorReactionCommand[64];

        private Func<float> _clock;
        private int _dispatchCounter;

        public WorldReactionModel Model => _model;
        public WorldAnimationProfileSO Profile => _profile;

        public event Action<WorldReactionWavePayload> OnReactionWaveDispatched;
        public event Action<WorldMoodSnapshot> OnMoodUpdated;
        public event Action OnPresentationReset;

        public void ConfigureForTest(
            WorldAnimationProfileSO profile,
            WorldReactionView reactionView,
            Func<float> clock = null)
        {
            _profile = profile;
            _reactionView = reactionView;
            _clock = clock;

            if (_reactionView != null)
            {
                _reactionView.Configure(this);
            }
        }

        private void Awake()
        {
            if (_reactionView == null)
            {
                TryGetComponent(out _reactionView);
            }

            if (_reactionView != null)
            {
                _reactionView.Configure(this);
            }
        }

        private void OnDestroy()
        {
            OnReactionWaveDispatched = null;
            OnMoodUpdated = null;
            OnPresentationReset = null;
        }

        public void PlayLineClear(in WorldLineClearContext context)
        {
            if (_profile == null) return;

            WorldReactionTier tier = _model.EvaluateLineClearTier(context.TotalLinesCleared, in _profile.TierThresholds);
            if (tier == WorldReactionTier.None) return;

            WorldTierDirective directive = _profile.GetDirective(tier);
            if (!_model.TryAcquireReactionWindow(tier, GetNowSeconds(), directive.cooldownSeconds, out bool isPreemption))
            {
                return;
            }

            Vector3 epicenter = ResolveLineClearEpicenter(context.ComboVFXPositions, _profile.DefaultBoardCenter);
            DispatchWave(tier, in directive, epicenter, isPreemption);
        }

        public void PlayTableClear(in WorldTableClearContext context)
        {
            if (_profile == null) return;

            const WorldReactionTier tier = WorldReactionTier.TableClear;
            WorldTierDirective directive = _profile.GetDirective(tier);
            if (!_model.TryAcquireReactionWindow(tier, GetNowSeconds(), directive.cooldownSeconds, out bool isPreemption))
            {
                return;
            }

            DispatchWave(tier, in directive, _profile.DefaultBoardCenter, isPreemption);
        }

        public void PlayComboChanged(in WorldComboContext context)
        {
            WorldMoodConfig config = _profile != null ? _profile.MoodConfig : WorldMoodConfig.Default;
            WorldMoodSnapshot snapshot = _model.SetCombo(context.CurrentCombo, in config);
            OnMoodUpdated?.Invoke(snapshot);
        }

        public void PlayStressStateChanged(in WorldStressContext context)
        {
            WorldMoodConfig config = _profile != null ? _profile.MoodConfig : WorldMoodConfig.Default;
            WorldMoodSnapshot snapshot = _model.SetStress(context.IsInStress, context.OccupancyRatio, in config);
            OnMoodUpdated?.Invoke(snapshot);
        }

        public void PlayGameOver()
        {
            if (_profile == null) return;

            const WorldReactionTier tier = WorldReactionTier.GameOver;
            WorldTierDirective directive = _profile.GetDirective(tier);
            if (!_model.TryAcquireReactionWindow(tier, GetNowSeconds(), directive.cooldownSeconds, out bool isPreemption))
            {
                return;
            }

            DispatchWave(tier, in directive, _profile.DefaultBoardCenter, isPreemption);
        }

        public void ResetPresentation()
        {
            _model.Reset();
            WorldMoodConfig config = _profile != null ? _profile.MoodConfig : WorldMoodConfig.Default;
            OnMoodUpdated?.Invoke(_model.GetMoodSnapshot(in config));
            OnPresentationReset?.Invoke();
        }

        private void DispatchWave(
            WorldReactionTier tier,
            in WorldTierDirective directive,
            Vector3 epicenter,
            bool isPreemption)
        {
            int selectedCount = BuildSortedActorCommands(tier, in directive, epicenter);
            var payload = new WorldReactionWavePayload(
                tier,
                isPreemption,
                epicenter,
                _profile.DefaultBoardCenter,
                directive.intensity,
                directive.durationScale,
                selectedCount,
                _commandBuffer,
                _profile);

            OnReactionWaveDispatched?.Invoke(payload);
        }

        private int BuildSortedActorCommands(
            WorldReactionTier tier,
            in WorldTierDirective directive,
            Vector3 epicenter)
        {
            if (_reactionView == null || directive.maxParticipatingActors <= 0 || directive.participationRatio <= 0f)
            {
                return 0;
            }

            IReadOnlyList<WorldDecorActorView> actors = _reactionView.ActiveActors;
            if (actors == null || actors.Count == 0)
            {
                return 0;
            }

            float maxRadius = _profile.MaxReactionRadius;
            float maxRadiusSq = maxRadius > 0f ? maxRadius * maxRadius : float.PositiveInfinity;
            int candidateCount = 0;

            for (int i = 0; i < actors.Count && candidateCount < _candidateBuffer.Length; i++)
            {
                WorldDecorActorView actor = actors[i];
                if (actor == null || !actor.isActiveAndEnabled || actor.Archetype == null)
                {
                    continue;
                }

                WorldDecorArchetypeSO resolvedArchetype = _profile.ResolveArchetype(actor.Archetype);
                if (resolvedArchetype == null || !resolvedArchetype.ParticipatesInReactions)
                {
                    continue;
                }

                WorldDecorMotionSO motion = resolvedArchetype.ResolveReactionMotion(tier);
                if (motion == null)
                {
                    continue;
                }

                Vector3 pos = actor.WorldPosition;
                float dx = pos.x - epicenter.x;
                float dz = pos.z - epicenter.z;
                float sqrDist = dx * dx + dz * dz;
                if (sqrDist > maxRadiusSq)
                {
                    continue;
                }

                _candidateBuffer[candidateCount++] = new ActorCandidate
                {
                    Actor = actor,
                    Motion = motion,
                    SqrDistance = sqrDist,
                    Seed = candidateCount
                };
            }

            if (candidateCount == 0)
            {
                return 0;
            }

            // In-place insertion sort keeps reaction dispatch strictly 0 B GC allocation
            for (int i = 1; i < candidateCount; i++)
            {
                ActorCandidate key = _candidateBuffer[i];
                int j = i - 1;
                while (j >= 0 && _candidateBuffer[j].SqrDistance > key.SqrDistance)
                {
                    _candidateBuffer[j + 1] = _candidateBuffer[j];
                    j--;
                }
                _candidateBuffer[j + 1] = key;
            }

            int desiredByRatio = Mathf.CeilToInt(candidateCount * Mathf.Clamp01(directive.participationRatio));
            int selectedCount = Mathf.Min(
                candidateCount,
                Mathf.Min(directive.maxParticipatingActors, Mathf.Min(_commandBuffer.Length, desiredByRatio)));

            if (selectedCount <= 0)
            {
                return 0;
            }

            WorldStaggerSO stagger = _profile.GetStaggerForTier(tier);
            _dispatchCounter++;

            for (int i = 0; i < selectedCount; i++)
            {
                ActorCandidate c = _candidateBuffer[i];
                float staggerDelay = stagger != null
                    ? stagger.CalculateDelay(c.Actor.WorldPosition, epicenter, i, selectedCount)
                    : 0f;

                var motionContext = new WorldMotionContext(
                    tier,
                    directive.intensity,
                    directive.durationScale,
                    _model.CurrentCombo,
                    _model.IsInStress,
                    epicenter,
                    i,
                    selectedCount,
                    c.Seed + _dispatchCounter);

                _commandBuffer[i] = new WorldActorReactionCommand(
                    c.Actor,
                    c.Motion,
                    directive.baseDelay + staggerDelay,
                    in motionContext);
            }

            return selectedCount;
        }

        private float GetNowSeconds()
        {
            return _clock != null ? _clock() : Time.unscaledTime;
        }

        private static Vector3 ResolveLineClearEpicenter(
            IReadOnlyList<Vector3> comboPositions,
            Vector3 fallbackBoardCenter)
        {
            if (comboPositions == null || comboPositions.Count == 0)
            {
                return fallbackBoardCenter;
            }

            Vector3 sum = Vector3.zero;
            for (int i = 0; i < comboPositions.Count; i++)
            {
                sum += comboPositions[i];
            }

            return sum / comboPositions.Count;
        }
    }
}
