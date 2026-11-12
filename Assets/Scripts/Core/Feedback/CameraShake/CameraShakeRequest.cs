using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Allocation-free request structure passed to camera shake services and backends.
    /// </summary>
    public readonly struct CameraShakeRequest
    {
        public CameraShakeFeedbackConfig Config { get; }
        public Vector3? ExplicitPosition { get; }
        public Vector3 ExplicitDirection { get; }
        public float EffectiveAmplitude { get; }

        public CameraShakeRequest(
            CameraShakeFeedbackConfig config,
            Vector3? explicitPosition = null,
            Vector3 explicitDirection = default,
            float effectiveAmplitude = 0f)
        {
            Config = config;
            ExplicitPosition = explicitPosition;
            ExplicitDirection = explicitDirection;
            EffectiveAmplitude = effectiveAmplitude;
        }
    }
}
