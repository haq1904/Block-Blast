using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Passive scene actor attached to individual 3D world decor objects.
    /// Drives finite ambient idle loops and executes reaction commands from WorldReactionView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldDecorActorView : MonoBehaviour
    {
        [Header("Archetype & Pivot")]
        [Tooltip("Category profile driving weighted ambient idle motions and clear tier reactions.")]
        [SerializeField] private WorldDecorArchetypeSO _archetype;

        [Tooltip("Optional explicit child pivot transform; defaults to AnimationPivot child or self.")]
        [SerializeField] private Transform _motionPivot;

        private WorldReactionView _reactionView;
        private WorldDecorRig _rig;
        private bool _isCanonicalCached;

        private Tween _idleTimerTween;
        private Tween _reactionDelayTween;

        private float _idleIntervalMultiplier = 1f;
        private float _idleAmplitudeMultiplier = 1f;
        private int _seedCounter;

        private WorldDecorMotionSO _pendingMotion;
        private WorldMotionContext _pendingContext;
        private IPoolService _pendingPoolService;

        private TweenCallback _triggerIdleCallback;
        private TweenCallback _resumeIdleCallback;
        private TweenCallback _executePendingReactionCallback;

        public WorldDecorArchetypeSO Archetype => _archetype;

        public Transform MotionTarget
        {
            get
            {
                CacheCanonicalTransform();
                return _rig.Target;
            }
        }

        public Vector3 WorldPosition => MotionTarget != null ? MotionTarget.position : transform.position;

        public void Configure(WorldDecorArchetypeSO archetype, Transform motionPivot = null)
        {
            _archetype = archetype;
            _motionPivot = motionPivot;
            _isCanonicalCached = false;
            CacheCanonicalTransform();
        }

        private void Awake()
        {
            EnsureCallbacksInitialized();
            _reactionView = GetComponentInParent<WorldReactionView>(true);
            CacheCanonicalTransform();
        }

        private void OnEnable()
        {
            EnsureCallbacksInitialized();
            if (_reactionView == null)
            {
                _reactionView = GetComponentInParent<WorldReactionView>(true);
            }

            CacheCanonicalTransform();
            ResetToCanonicalImmediate();
            _reactionView?.RegisterActor(this);
            ScheduleNextIdle(isInitial: true);
        }

        private void OnDisable()
        {
            KillAllMotionsAndRestore();
            _reactionView?.UnregisterActor(this);
        }

        private void OnDestroy()
        {
            KillTimers();
            if (_rig.IsValid && _rig.Target.gameObject.scene.isLoaded)
            {
                DOTween.Kill(_rig.Target, complete: false);
                _rig.Target.DOKill(complete: false);
            }
        }

        public void ApplyMood(in WorldMoodSnapshot mood)
        {
            _idleIntervalMultiplier = Mathf.Max(0.25f, mood.IdleIntervalMultiplier);
            _idleAmplitudeMultiplier = Mathf.Max(0.25f, mood.IdleAmplitudeMultiplier);
        }

        public void PlayReaction(
            WorldDecorMotionSO motion,
            in WorldMotionContext context,
            IPoolService poolService = null,
            float delaySeconds = 0f)
        {
            if (motion == null || !isActiveAndEnabled) return;

            EnsureCallbacksInitialized();
            CacheCanonicalTransform();
            KillAllMotionsAndRestore();

            if (delaySeconds <= 0.005f)
            {
                ExecuteReactionNow(motion, in context, poolService);
                return;
            }

            _pendingMotion = motion;
            _pendingContext = context;
            _pendingPoolService = poolService;
            _reactionDelayTween = DOVirtual.DelayedCall(delaySeconds, _executePendingReactionCallback)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }

        public void ResetToCanonicalImmediate()
        {
            CacheCanonicalTransform();
            KillAllMotionsAndRestore();
        }

        public void ScheduleNextIdle(bool isInitial = false)
        {
            KillTimers();
            if (!isActiveAndEnabled || _archetype == null || !_archetype.EnableIdleLoop)
            {
                return;
            }

            Vector2 range = isInitial ? _archetype.InitialDelayRange : _archetype.IdleIntervalRange;
            float minWait = Mathf.Max(0.05f, Mathf.Min(range.x, range.y));
            float maxWait = Mathf.Max(minWait, Mathf.Max(range.x, range.y));
            float waitTime = Random.Range(minWait, maxWait);
            if (!isInitial)
            {
                waitTime *= _idleIntervalMultiplier;
            }

            EnsureCallbacksInitialized();
            _idleTimerTween = DOVirtual.DelayedCall(Mathf.Max(0.05f, waitTime), _triggerIdleCallback)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }

        private void ExecutePendingReaction()
        {
            WorldDecorMotionSO motion = _pendingMotion;
            WorldMotionContext context = _pendingContext;
            IPoolService poolService = _pendingPoolService;
            _pendingMotion = null;
            _pendingPoolService = null;
            _reactionDelayTween = null;

            if (motion != null && isActiveAndEnabled)
            {
                ExecuteReactionNow(motion, in context, poolService);
            }
        }

        private void ExecuteReactionNow(
            WorldDecorMotionSO motion,
            in WorldMotionContext context,
            IPoolService poolService)
        {
            IPoolService livePool = WorldDecorMotionSO.ResolveLivePoolService(poolService);
            float duration = motion.Play(in _rig, in context, livePool);
            ScheduleResumeIdle(duration + 0.05f);
        }

        private void TriggerIdleMotion()
        {
            _idleTimerTween = null;
            if (!isActiveAndEnabled || _archetype == null || !_archetype.EnableIdleLoop)
            {
                return;
            }

            WorldDecorMotionSO idleMotion = _archetype.PickWeightedIdle(Random.value);
            if (idleMotion == null)
            {
                ScheduleNextIdle(isInitial: false);
                return;
            }

            IPoolService livePool = WorldDecorMotionSO.ResolveLivePoolService();

            _seedCounter++;
            var context = new WorldMotionContext(
                WorldReactionTier.None,
                _idleAmplitudeMultiplier,
                1f,
                0,
                false,
                WorldPosition,
                0,
                1,
                _seedCounter);

            float duration = idleMotion.Play(in _rig, in context, livePool);
            ScheduleResumeIdle(Mathf.Max(0.1f, duration) + 0.05f);
        }

        private void ScheduleResumeIdle(float delaySeconds)
        {
            _idleTimerTween?.Kill();
            EnsureCallbacksInitialized();
            _idleTimerTween = DOVirtual.DelayedCall(Mathf.Max(0.05f, delaySeconds), _resumeIdleCallback)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }

        private void HandleMotionSequenceCompleted()
        {
            _idleTimerTween = null;
            WorldDecorMotionSO.RestoreTransform(in _rig);
            ScheduleNextIdle(isInitial: false);
        }

        private void CacheCanonicalTransform()
        {
            if (_isCanonicalCached && _rig.IsValid)
            {
                return;
            }

            Transform target = _motionPivot;
            if (target == null)
            {
                target = transform.Find(WorldDecorMotionSO.AnimationPivotName) ?? transform;
            }

            _rig = new WorldDecorRig(target, target.localPosition, target.localRotation, target.localScale);
            _isCanonicalCached = true;
        }

        private void KillAllMotionsAndRestore()
        {
            KillTimers();
            _pendingMotion = null;
            _pendingPoolService = null;

            if (_rig.IsValid && _rig.Target.gameObject.scene.isLoaded)
            {
                DOTween.Kill(_rig.Target, complete: false);
                _rig.Target.DOKill(complete: false);
                WorldDecorMotionSO.RestoreTransform(in _rig);
            }
        }

        private void KillTimers()
        {
            _idleTimerTween?.Kill(complete: false);
            _idleTimerTween = null;

            _reactionDelayTween?.Kill(complete: false);
            _reactionDelayTween = null;
        }

        private void EnsureCallbacksInitialized()
        {
            _triggerIdleCallback ??= TriggerIdleMotion;
            _resumeIdleCallback ??= HandleMotionSequenceCompleted;
            _executePendingReactionCallback ??= ExecutePendingReaction;
        }
    }
}
