using System;
using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Inline serializable configuration defining semantic haptic parameters.
    /// </summary>
    [Serializable]
    public sealed class HapticFeedbackConfig
    {
        [Tooltip("Whether haptic vibration is enabled for this profile.")]
        [SerializeField] private bool _enabled = true;

        [Tooltip("The semantic haptic pattern to trigger.")]
        [SerializeField] private HapticPattern _pattern = HapticPattern.ImpactLight;

        [Tooltip("Normalized intensity of the haptic effect [0..1].")]
        [SerializeField, Range(0f, 1f)] private float _intensity = 1f;

        public bool Enabled => _enabled;
        public HapticPattern Pattern => _pattern;
        public float Intensity => Mathf.Clamp01(_intensity);

        public HapticFeedbackConfig()
        {
        }

        public HapticFeedbackConfig(bool enabled, HapticPattern pattern, float intensity = 1f)
        {
            _enabled = enabled;
            _pattern = pattern;
            _intensity = Mathf.Clamp01(intensity);
        }

        public void ConfigureForTest(bool enabled, HapticPattern pattern, float intensity)
        {
            _enabled = enabled;
            _pattern = pattern;
            _intensity = Mathf.Clamp01(intensity);
        }
    }
}
