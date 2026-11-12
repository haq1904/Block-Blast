using System;
using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Pure camera shake service responsible for capability gating, validation, and amplitude calculation.
    /// </summary>
    public sealed class CameraShakeService : ICameraShakeService
    {
        private readonly ICameraShakeBackend _backend;
        private readonly CameraShakeSystemSettingsSO _settings;
        private readonly IFeedbackClock _clock;
        private readonly ICameraShakeDirectionResolver _directionResolver;

        private bool _enabled;
        private double _activeUntilRealtime;

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled && !value)
                {
                    StopActiveShake();
                }
                _enabled = value;
            }
        }

        public bool IsSupported => _backend != null && _backend.IsSupported;

        public bool IsShaking => _clock != null && _clock.RealtimeSinceStartup < _activeUntilRealtime;

        public CameraShakeService(
            ICameraShakeBackend backend,
            CameraShakeSystemSettingsSO settings,
            IFeedbackClock clock = null,
            ICameraShakeDirectionResolver directionResolver = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _backend = backend ?? NullCameraShakeBackend.Instance;
            _clock = clock ?? UnityRealtimeFeedbackClock.Instance;
            _directionResolver = directionResolver ?? CameraShakeDirectionResolver.Default;

            _enabled = _settings.EnabledByDefault;
        }

        public bool TryPlay(in CameraShakeRequest request)
        {
            if (IsShaking)
            {
                return false;
            }

            if (!Enabled || _backend == null || !_backend.IsSupported)
            {
                return false;
            }

            if (request.Config == null || !request.Config.Enabled)
            {
                return false;
            }

            float effectiveAmplitude = request.Config.Amplitude * _settings.GlobalIntensity;
            if (effectiveAmplitude <= 0f)
            {
                return false;
            }

            Vector3 resolvedDirection = request.ExplicitDirection.sqrMagnitude > 0.0001f
                ? request.ExplicitDirection.normalized
                : _directionResolver.Resolve(
                    request.Config.DefaultDirection,
                    request.Config.UseRandomDirection);

            CameraShakeRequest normalizedRequest = new CameraShakeRequest(
                request.Config,
                request.ExplicitPosition,
                resolvedDirection,
                effectiveAmplitude);

            if (!_backend.TryPlay(in normalizedRequest))
            {
                return false;
            }

            _activeUntilRealtime = _clock.RealtimeSinceStartup + request.Config.Duration;
            return true;
        }

        public void StopActiveShake()
        {
            _activeUntilRealtime = 0;
            _backend?.StopActiveShake();
        }
    }
}
