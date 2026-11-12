using System;
using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Backend-neutral impulse shapes matching standard impulse response curves.
    /// </summary>
    public enum CameraShakeImpulseShape
    {
        Custom = 0,
        Recoil = 1,
        Bump = 2,
        Explosion = 3,
        Rumble = 4
    }

    /// <summary>
    /// Inline serializable configuration defining camera shake impulse parameters without referencing specific camera packages.
    /// </summary>
    [Serializable]
    public sealed class CameraShakeFeedbackConfig
    {
        [Tooltip("Whether camera shake is enabled for this profile.")]
        [SerializeField] private bool _enabled = true;

        [Tooltip("Impulse response shape curve.")]
        [SerializeField] private CameraShakeImpulseShape _shape = CameraShakeImpulseShape.Bump;

        [Tooltip("Baseline amplitude in world units.")]
        [SerializeField, Min(0f)] private float _amplitude = 0.5f;

        [Tooltip("Total duration of the impulse in seconds.")]
        [SerializeField, Min(0f)] private float _duration = 0.2f;

        [Tooltip("Waveform used only when Shape is Custom. Each peak and trough creates one visible camera movement.")]
        [SerializeField] private AnimationCurve _customShape = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.15f, 1f),
            new Keyframe(1f, 0f));

        [Tooltip("Default direction vector for the impulse if none is explicitly specified in the request.")]
        [SerializeField] private Vector3 _defaultDirection = Vector3.down;

        [Tooltip("Whether to randomize non-zero axis directions symmetrically.")]
        [SerializeField] private bool _useRandomDirection = false;

        public bool Enabled => _enabled;
        public CameraShakeImpulseShape Shape => _shape;
        public float Amplitude => Mathf.Max(0f, _amplitude);
        public float Duration => Mathf.Max(0f, _duration);
        public AnimationCurve CustomShape => _customShape;
        public bool UseRandomDirection => _useRandomDirection;
        public Vector3 DefaultDirection
        {
            get
            {
                if (_defaultDirection.sqrMagnitude < 0.0001f)
                {
                    return Vector3.down;
                }
                return _defaultDirection.normalized;
            }
        }

        public CameraShakeFeedbackConfig()
        {
        }

        public CameraShakeFeedbackConfig(
            bool enabled,
            CameraShakeImpulseShape shape,
            float amplitude,
            float duration,
            Vector3 defaultDirection = default,
            bool useRandomDirection = false)
        {
            _enabled = enabled;
            _shape = shape;
            _amplitude = Mathf.Max(0f, amplitude);
            _duration = Mathf.Max(0f, duration);
            _defaultDirection = defaultDirection == default ? Vector3.down : defaultDirection;
            _useRandomDirection = useRandomDirection;
        }

        public void ConfigureForTest(
            bool enabled,
            CameraShakeImpulseShape shape,
            float amplitude,
            float duration,
            Vector3 defaultDirection = default,
            bool useRandomDirection = false)
        {
            _enabled = enabled;
            _shape = shape;
            _amplitude = Mathf.Max(0f, amplitude);
            _duration = Mathf.Max(0f, duration);
            _defaultDirection = defaultDirection == default ? Vector3.down : defaultDirection;
            _useRandomDirection = useRandomDirection;
        }
    }
}
