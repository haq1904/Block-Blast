using System;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;

namespace BlockBlast.Features.Feedback.DebugTools
{
    public readonly struct FeedbackQuickTestStatus
    {
        public readonly bool HasHapticService;
        public readonly bool HapticEnabled;
        public readonly bool HapticSupported;
        public readonly bool HasCameraShakeService;
        public readonly bool ShakeEnabled;
        public readonly bool ShakeSupported;
        public readonly string LastActionSummary;

        public FeedbackQuickTestStatus(
            bool hasHapticService,
            bool hapticEnabled,
            bool hapticSupported,
            bool hasCameraShakeService,
            bool shakeEnabled,
            bool shakeSupported,
            string lastActionSummary)
        {
            HasHapticService = hasHapticService;
            HapticEnabled = hapticEnabled;
            HapticSupported = hapticSupported;
            HasCameraShakeService = hasCameraShakeService;
            ShakeEnabled = shakeEnabled;
            ShakeSupported = shakeSupported;
            LastActionSummary = lastActionSummary ?? string.Empty;
        }
    }

    /// <summary>
    /// Pure C# coordinator driving the feedback quick-test session.
    /// Owns an isolated FeedbackProfilePlayer so testing never mutates gameplay cooldown state.
    /// </summary>
    public sealed class FeedbackQuickTestSession
    {
        private readonly FeedbackQuickTestCatalogSO _catalog;
        private readonly FeedbackProfilePlayer _player;
        private readonly Func<IHapticService> _hapticResolver;
        private readonly Func<ICameraShakeService> _cameraResolver;

        private int _selectedIndex;
        private FeedbackQuickTestPositionPreset _positionPreset = FeedbackQuickTestPositionPreset.Center;
        private bool _ignoreCooldown = true;
        private bool _tapToPlay = true;
        private string _lastActionSummary = "Ready";

        public int SelectedIndex => _selectedIndex;
        public FeedbackQuickTestPositionPreset PositionPreset => _positionPreset;
        public bool IgnoreCooldown => _ignoreCooldown;
        public bool TapToPlay => _tapToPlay;
        public string LastActionSummary => _lastActionSummary;

        public FeedbackQuickTestSession(
            FeedbackQuickTestCatalogSO catalog,
            FeedbackProfilePlayer player = null,
            Func<IHapticService> hapticResolver = null,
            Func<ICameraShakeService> cameraResolver = null)
        {
            _catalog = catalog;
            _hapticResolver = hapticResolver ?? DefaultHapticResolver;
            _cameraResolver = cameraResolver ?? DefaultCameraResolver;
            _player = player ?? new FeedbackProfilePlayer(_hapticResolver, _cameraResolver);
        }

        public bool SelectProfile(int index)
        {
            if (_catalog == null || _catalog.Entries == null || index < 0 || index >= _catalog.Entries.Count)
            {
                return false;
            }

            _selectedIndex = index;
            if (_tapToPlay)
            {
                return TriggerSelected();
            }

            _lastActionSummary = $"Selected: {_catalog.Entries[_selectedIndex].DisplayName}";
            return true;
        }

        public void SetPositionPreset(FeedbackQuickTestPositionPreset preset)
        {
            _positionPreset = preset;
        }

        public void SetIgnoreCooldown(bool ignoreCooldown)
        {
            _ignoreCooldown = ignoreCooldown;
        }

        public void SetTapToPlay(bool tapToPlay)
        {
            _tapToPlay = tapToPlay;
        }

        public bool TriggerSelected()
        {
            if (_catalog == null || _catalog.Entries == null || _catalog.Entries.Count == 0)
            {
                _lastActionSummary = "No profiles configured";
                return false;
            }

            if (_selectedIndex < 0 || _selectedIndex >= _catalog.Entries.Count)
            {
                _selectedIndex = 0;
            }

            var entry = _catalog.Entries[_selectedIndex];
            if (entry == null || entry.Profile == null)
            {
                _lastActionSummary = "Selected profile is missing";
                return false;
            }

            if (_ignoreCooldown)
            {
                _player.ResetCooldowns();
            }

            Vector3 worldPos = _catalog.GetWorldPosition(_positionPreset);
            bool coolingDown = !_ignoreCooldown && _player.IsProfileCoolingDown(entry.Profile);
            bool played = _player.TryPlay(entry.Profile, worldPos);

            if (played)
            {
                _lastActionSummary = $"Played {entry.DisplayName} ({_positionPreset})";
            }
            else if (coolingDown)
            {
                _lastActionSummary = $"Blocked {entry.DisplayName}: Cooling down";
            }
            else
            {
                _lastActionSummary = BuildBlockedReason(entry.DisplayName);
            }

            return played;
        }

        public FeedbackQuickTestStatus GetStatus()
        {
            IHapticService haptic = _hapticResolver != null ? _hapticResolver() : null;
            ICameraShakeService shake = _cameraResolver != null ? _cameraResolver() : null;

            bool hasHaptic = haptic != null;
            bool hapticEnabled = hasHaptic && haptic.Enabled;
            bool hapticSupported = hasHaptic && haptic.Capabilities != HapticCapabilities.None;

            bool hasShake = shake != null;
            bool shakeEnabled = hasShake && shake.Enabled;
            bool shakeSupported = hasShake && shake.IsSupported;

            return new FeedbackQuickTestStatus(
                hasHaptic,
                hapticEnabled,
                hapticSupported,
                hasShake,
                shakeEnabled,
                shakeSupported,
                _lastActionSummary);
        }

        private string BuildBlockedReason(string label)
        {
            var status = GetStatus();
            if (!status.HasHapticService && !status.HasCameraShakeService)
            {
                return $"Skipped {label}: No services";
            }

            if (!status.ShakeEnabled && !status.HapticEnabled)
            {
                return $"Skipped {label}: Shake & Haptic OFF";
            }

            if (status.HasCameraShakeService && status.ShakeEnabled && status.ShakeSupported && _cameraResolver()?.IsShaking == true)
            {
                return $"Skipped {label}: Camera already shaking";
            }

            return $"Skipped {label}: Unsupported or disabled";
        }

        private static IHapticService DefaultHapticResolver()
        {
            return ServiceLocator.TryGet<IHapticService>(out var service) ? service : null;
        }

        private static ICameraShakeService DefaultCameraResolver()
        {
            return ServiceLocator.TryGet<ICameraShakeService>(out var service) ? service : null;
        }
    }
}
