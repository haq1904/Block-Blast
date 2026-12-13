using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Hub view on WorldContentRoot subscribing to WorldReactionController pure C# events.
    /// Dispatches reaction commands to active WorldDecorActorView instances and coordinates pooled VFX/SFX.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldReactionView : MonoBehaviour
    {
        [Tooltip("Controller driving reaction dispatch and mood updates for this world scene.")]
        [SerializeField] private WorldReactionController _controller;

        private readonly List<WorldDecorActorView> _activeActors = new(64);
        private IPoolService _poolService;
        private ISoundFXService _soundFxService;
        private Sequence _globalVfxSequence;
        private bool _isSubscribed;

        public IReadOnlyList<WorldDecorActorView> ActiveActors => _activeActors;

        public void Configure(WorldReactionController controller)
        {
            Unsubscribe();
            _controller = controller;
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        public void RegisterActor(WorldDecorActorView actor)
        {
            if (actor == null) return;

            for (int i = 0; i < _activeActors.Count; i++)
            {
                if (_activeActors[i] == actor)
                {
                    return;
                }
            }

            _activeActors.Add(actor);
        }

        public void UnregisterActor(WorldDecorActorView actor)
        {
            if (actor == null) return;

            for (int i = _activeActors.Count - 1; i >= 0; i--)
            {
                if (_activeActors[i] == actor || _activeActors[i] == null)
                {
                    _activeActors.RemoveAt(i);
                }
            }
        }

        private void Awake()
        {
            if (_controller == null)
            {
                TryGetComponent(out _controller);
            }
        }

        private void OnEnable()
        {
            if (_controller == null)
            {
                TryGetComponent(out _controller);
            }

            Subscribe();
        }

        private void OnDisable()
        {
            KillGlobalSequence();
            Unsubscribe();
        }

        private void OnDestroy()
        {
            KillGlobalSequence();
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_isSubscribed || _controller == null) return;

            _controller.OnReactionWaveDispatched += HandleReactionWaveDispatched;
            _controller.OnMoodUpdated += HandleMoodUpdated;
            _controller.OnPresentationReset += HandlePresentationReset;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed || _controller == null) return;

            _controller.OnReactionWaveDispatched -= HandleReactionWaveDispatched;
            _controller.OnMoodUpdated -= HandleMoodUpdated;
            _controller.OnPresentationReset -= HandlePresentationReset;
            _isSubscribed = false;
        }

        private void HandleReactionWaveDispatched(WorldReactionWavePayload payload)
        {
            ResolveServices();
            KillGlobalSequence();

            if (payload.Commands != null)
            {
                for (int i = 0; i < payload.CommandCount; i++)
                {
                    WorldActorReactionCommand cmd = payload.Commands[i];
                    if (cmd.Actor != null && cmd.Motion != null)
                    {
                        cmd.Actor.PlayReaction(cmd.Motion, in cmd.MotionContext, _poolService, cmd.DelaySeconds);
                    }
                }
            }

            ScheduleGlobalVfxAndSfx(in payload);
        }

        private void HandleMoodUpdated(WorldMoodSnapshot mood)
        {
            for (int i = _activeActors.Count - 1; i >= 0; i--)
            {
                WorldDecorActorView actor = _activeActors[i];
                if (actor != null)
                {
                    actor.ApplyMood(in mood);
                }
                else
                {
                    _activeActors.RemoveAt(i);
                }
            }
        }

        private void HandlePresentationReset()
        {
            KillGlobalSequence();

            for (int i = _activeActors.Count - 1; i >= 0; i--)
            {
                WorldDecorActorView actor = _activeActors[i];
                if (actor != null)
                {
                    actor.ResetToCanonicalImmediate();
                    actor.ScheduleNextIdle(isInitial: true);
                }
                else
                {
                    _activeActors.RemoveAt(i);
                }
            }
        }

        private void ScheduleGlobalVfxAndSfx(in WorldReactionWavePayload payload)
        {
            if (payload.Profile == null) return;

            WorldTierDirective directive = payload.Profile.GetDirective(payload.Tier);
            bool hasSfx = directive.sfxClip != null && IsLiveUnityService(_soundFxService);
            bool hasVfx = WorldDecorMotionSO.IsLivePoolService(_poolService) && directive.vfxBursts != null && directive.vfxBursts.Length > 0;
            if (!hasSfx && !hasVfx) return;

            Sequence seq = DOTween.Sequence();
            seq.SetTarget(gameObject);
            seq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (hasSfx)
            {
                AudioClip clip = directive.sfxClip;
                float vol = directive.sfxVolume > 0f ? directive.sfxVolume : 0.6f;
                ISoundFXService sfx = _soundFxService;
                seq.InsertCallback(Mathf.Max(0f, directive.baseDelay), () =>
                {
                    if (this != null && isActiveAndEnabled && gameObject.scene.isLoaded && IsLiveUnityService(sfx))
                    {
                        sfx.PlaySound(clip, vol);
                    }
                });
            }

            if (hasVfx)
            {
                IPoolService pool = _poolService;
                for (int i = 0; i < directive.vfxBursts.Length; i++)
                {
                    WorldPooledVfxBurstConfig burst = directive.vfxBursts[i];
                    if (burst.vfxPrefab == null) continue;

                    GameObject prefab = burst.vfxPrefab;
                    Vector3 origin = burst.useBoardCenter ? payload.BoardCenterWorldPos : payload.EpicenterWorldPos;
                    Vector3 spawnPos = origin + burst.offsetFromEpicenter;

                    seq.InsertCallback(Mathf.Max(0f, burst.delaySeconds), () =>
                    {
                        if (this == null || !isActiveAndEnabled || !gameObject.scene.isLoaded)
                        {
                            return;
                        }

                        IPoolService livePool = WorldDecorMotionSO.ResolveLivePoolService(pool);
                        if (livePool != null)
                        {
                            livePool.SpawnObject(prefab, spawnPos, Quaternion.identity, PoolType.ParticleSystem);
                        }
                    });
                }
            }

            seq.OnComplete(() =>
            {
                if (_globalVfxSequence == seq)
                {
                    _globalVfxSequence = null;
                }
            });

            _globalVfxSequence = seq;
        }

        private void ResolveServices()
        {
            if (!WorldDecorMotionSO.IsLivePoolService(_poolService))
            {
                _poolService = null;
                ServiceLocator.TryGet(out _poolService);
            }

            if (!IsLiveUnityService(_soundFxService))
            {
                _soundFxService = null;
                ServiceLocator.TryGet(out _soundFxService);
            }
        }

        private static bool IsLiveUnityService<T>(T service) where T : class
        {
            if (service == null) return false;
            return !(service is UnityEngine.Object unityObj) || unityObj != null;
        }

        private void KillGlobalSequence()
        {
            _globalVfxSequence?.Kill(complete: false);
            _globalVfxSequence = null;
        }
    }
}
