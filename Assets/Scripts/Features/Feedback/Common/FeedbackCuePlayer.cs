using System;
using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Common
{
    /// <summary>
    /// Pure C# playback engine for FeedbackCueSO assets.
    /// Manages per-cue cooldown timestamps and dispatches independently to haptics and camera shake.
    /// </summary>
    public sealed class FeedbackCuePlayer
    {
        private readonly Func<IHapticService> _hapticResolver;
        private readonly Func<ICameraShakeService> _cameraResolver;
        private readonly Func<float> _timeProvider;
        private readonly Dictionary<FeedbackCueSO, float> _lastPlayedTimes = new Dictionary<FeedbackCueSO, float>();

        public FeedbackCuePlayer(
            Func<IHapticService> hapticResolver = null,
            Func<ICameraShakeService> cameraResolver = null,
            Func<float> timeProvider = null)
        {
            _hapticResolver = hapticResolver ?? DefaultHapticResolver;
            _cameraResolver = cameraResolver ?? DefaultCameraResolver;
            _timeProvider = timeProvider ?? (() => Time.unscaledTime);
        }

        public bool IsCueCoolingDown(FeedbackCueSO cue)
        {
            if (cue == null || cue.CooldownSeconds <= 0f)
            {
                return false;
            }

            if (_lastPlayedTimes.TryGetValue(cue, out float lastTime))
            {
                float now = _timeProvider();
                return (now - lastTime) < cue.CooldownSeconds;
            }

            return false;
        }

        public bool TryPlay(FeedbackCueSO cue, Vector3? position = null)
        {
            if (cue == null)
            {
                return false;
            }

            if (IsCueCoolingDown(cue))
            {
                return false;
            }

            bool playedAny = false;

            // Trigger haptics if configured
            if (cue.HapticProfile != null)
            {
                var haptics = _hapticResolver();
                if (haptics != null && haptics.Enabled)
                {
                    playedAny |= haptics.TryPlay(cue.HapticProfile, cue.HapticIntensityScale);
                }
            }

            // Trigger camera shake if configured
            if (cue.CameraShakeProfile != null)
            {
                var camera = _cameraResolver();
                if (camera != null && camera.Enabled && camera.IsSupported)
                {
                    var request = new CameraShakeRequest(
                        profile: cue.CameraShakeProfile,
                        runtimeIntensityScale: cue.CameraIntensityScale,
                        explicitPosition: position);

                    playedAny |= camera.TryPlay(request);
                }
            }

            if (playedAny)
            {
                _lastPlayedTimes[cue] = _timeProvider();
            }

            return playedAny;
        }

        public void ResetCooldowns()
        {
            _lastPlayedTimes.Clear();
        }

        private static IHapticService DefaultHapticResolver()
        {
            ServiceLocator.TryGet<IHapticService>(out var service);
            return service;
        }

        private static ICameraShakeService DefaultCameraResolver()
        {
            ServiceLocator.TryGet<ICameraShakeService>(out var service);
            return service;
        }
    }
}
