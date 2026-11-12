using System;
using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Common
{
    /// <summary>
    /// Pure C# playback engine for FeedbackProfileSO assets.
    /// Manages per-profile cooldown timestamps and dispatches independently to haptics and camera shake.
    /// </summary>
    public sealed class FeedbackProfilePlayer
    {
        private readonly Func<IHapticService> _hapticResolver;
        private readonly Func<ICameraShakeService> _cameraResolver;
        private readonly Func<float> _timeProvider;
        private readonly Dictionary<FeedbackProfileSO, float> _lastPlayedTimes = new Dictionary<FeedbackProfileSO, float>();

        public FeedbackProfilePlayer(
            Func<IHapticService> hapticResolver = null,
            Func<ICameraShakeService> cameraResolver = null,
            Func<float> timeProvider = null)
        {
            _hapticResolver = hapticResolver ?? DefaultHapticResolver;
            _cameraResolver = cameraResolver ?? DefaultCameraResolver;
            _timeProvider = timeProvider ?? (() => Time.unscaledTime);
        }

        public bool IsProfileCoolingDown(FeedbackProfileSO profile)
        {
            if (profile == null || profile.CooldownSeconds <= 0f)
            {
                return false;
            }

            if (_lastPlayedTimes.TryGetValue(profile, out float lastTime))
            {
                float now = _timeProvider();
                return (now - lastTime) < profile.CooldownSeconds;
            }

            return false;
        }

        public bool TryPlay(FeedbackProfileSO profile, Vector3? position = null)
        {
            if (profile == null)
            {
                return false;
            }

            if (IsProfileCoolingDown(profile))
            {
                return false;
            }

            bool playedAny = false;

            // Trigger haptics if configured and enabled
            if (profile.Haptic != null && profile.Haptic.Enabled)
            {
                var haptics = _hapticResolver();
                if (haptics != null && haptics.Enabled)
                {
                    playedAny |= haptics.TryPlay(profile.Haptic);
                }
            }

            // Trigger camera shake if configured and enabled
            if (profile.CameraShake != null && profile.CameraShake.Enabled)
            {
                var camera = _cameraResolver();
                if (camera != null && camera.Enabled && camera.IsSupported)
                {
                    var request = new CameraShakeRequest(
                        config: profile.CameraShake,
                        explicitPosition: position);

                    playedAny |= camera.TryPlay(in request);
                }
            }

            if (playedAny)
            {
                _lastPlayedTimes[profile] = _timeProvider();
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
