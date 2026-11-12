using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using Unity.Cinemachine;
using UnityEngine;

namespace BlockBlast.Integrations.Cinemachine
{
    /// <summary>
    /// Cinemachine 3 impulse adapter executing camera shake requests via CinemachineImpulseDefinition.
    /// </summary>
    public sealed class CinemachineCameraShakeBackend : MonoBehaviour, ICameraShakeBackend
    {
        /// <summary>
        /// Dedicated Cinemachine impulse channel mask bit for feedback camera shake.
        /// </summary>
        public const int FeedbackImpulseChannel = 2;

        [SerializeField]
        [Tooltip("Optional transform serving as default emitter origin. If unassigned, uses this GameObject's transform.")]
        private Transform _defaultEmitterOrigin;

        private sealed class CachedDefinition
        {
            public CameraShakeImpulseShape Shape { get; }
            public float Duration { get; }
            public AnimationCurve CustomShape { get; }
            public CinemachineImpulseDefinition Definition { get; }

            public CachedDefinition(
                CameraShakeImpulseShape shape,
                float duration,
                AnimationCurve customShape,
                CinemachineImpulseDefinition definition)
            {
                Shape = shape;
                Duration = duration;
                CustomShape = customShape;
                Definition = definition;
            }
        }

        private readonly Dictionary<CameraShakeFeedbackConfig, CachedDefinition> _definitionCache
            = new Dictionary<CameraShakeFeedbackConfig, CachedDefinition>();

        private CinemachineImpulseManager.ImpulseEvent _activeEvent;
        private double _activeUntilRealtime;

        public bool IsSupported => enabled && gameObject.activeInHierarchy;

        private void OnDisable()
        {
            StopActiveShake();
        }

        private void OnDestroy()
        {
            StopActiveShake();
            _definitionCache.Clear();
        }

        public bool TryPlay(in CameraShakeRequest request)
        {
            if (!IsSupported)
            {
                return false;
            }

            CameraShakeFeedbackConfig config = request.Config;
            if (config == null || !config.Enabled)
            {
                return false;
            }

            CinemachineImpulseDefinition definition = GetOrCreateDefinition(config);
            if (definition == null)
            {
                return false;
            }

            float effectiveAmplitude = request.EffectiveAmplitude;
            if (effectiveAmplitude <= 0f)
            {
                return false;
            }

            Vector3 direction = request.ExplicitDirection;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = config.DefaultDirection;
            }
            else
            {
                direction.Normalize();
            }

            Vector3 velocity = direction * effectiveAmplitude;

            Vector3 origin;
            if (request.ExplicitPosition.HasValue)
            {
                origin = request.ExplicitPosition.Value;
            }
            else if (_defaultEmitterOrigin != null)
            {
                origin = _defaultEmitterOrigin.position;
            }
            else
            {
                origin = transform.position;
            }

            StopActiveShake();

            CinemachineImpulseManager.ImpulseEvent evt = definition.CreateAndReturnEvent(origin, velocity);
            if (evt != null)
            {
                _activeEvent = evt;
                _activeUntilRealtime = Time.realtimeSinceStartupAsDouble + config.Duration;
                return true;
            }

            return false;
        }

        public void StopActiveShake()
        {
            if (_activeEvent != null)
            {
                if (Time.realtimeSinceStartupAsDouble < _activeUntilRealtime)
                {
                    float currentTime = CinemachineImpulseManager.Instance != null
                        ? CinemachineImpulseManager.Instance.CurrentTime
                        : Time.time;
                    _activeEvent.Cancel(currentTime, forceNoDecay: true);
                }
                _activeEvent = null;
            }

            _activeUntilRealtime = 0;
        }

        public CinemachineImpulseDefinition GetOrCreateDefinition(CameraShakeFeedbackConfig config)
        {
            if (config == null)
            {
                return null;
            }

            if (!_definitionCache.TryGetValue(config, out CachedDefinition cached)
                || cached.Shape != config.Shape
                || !Mathf.Approximately(cached.Duration, config.Duration)
                || cached.CustomShape != config.CustomShape)
            {
                cached = new CachedDefinition(
                    config.Shape,
                    config.Duration,
                    config.CustomShape,
                    BuildDefinition(config));

                _definitionCache[config] = cached;
            }

            return cached.Definition;
        }

        private static CinemachineImpulseDefinition BuildDefinition(CameraShakeFeedbackConfig config)
        {
            return new CinemachineImpulseDefinition
            {
                ImpulseChannel = FeedbackImpulseChannel,
                ImpulseShape = (CinemachineImpulseDefinition.ImpulseShapes)config.Shape,
                CustomImpulseShape = config.CustomShape,
                ImpulseDuration = config.Duration,
                ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
                Randomize = true,
                ImpactRadius = 100f,
                DissipationDistance = 100f,
                PropagationSpeed = 343f,
                DissipationMode = CinemachineImpulseManager.ImpulseEvent.DissipationModes.ExponentialDecay
            };
        }

        public void SetDefaultEmitterOriginForTesting(Transform origin)
        {
            _defaultEmitterOrigin = origin;
        }
    }
}
