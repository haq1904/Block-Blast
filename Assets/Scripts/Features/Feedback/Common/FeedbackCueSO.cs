using BlockBlast.Core.Feedback;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Common
{
    /// <summary>
    /// Reusable configuration asset composing haptic and camera shake feedback for a gameplay moment.
    /// Stateless data asset; runtime timestamps are tracked by FeedbackCuePlayer.
    /// </summary>
    [CreateAssetMenu(fileName = "Cue_New", menuName = "BlockBlast/Feedback/Feedback Cue")]
    public class FeedbackCueSO : ScriptableObject
    {
        [Header("Haptics")]
        [Tooltip("Optional haptic profile to trigger.")]
        [SerializeField] private HapticProfileSO _hapticProfile;

        [Tooltip("Intensity multiplier applied to the haptic profile [0..1].")]
        [SerializeField, Range(0f, 1f)] private float _hapticIntensityScale = 1f;

        [Header("Camera Shake")]
        [Tooltip("Optional camera shake profile to trigger.")]
        [SerializeField] private CameraShakeProfileSO _cameraShakeProfile;

        [Tooltip("Intensity multiplier applied to the camera shake profile [0..1].")]
        [SerializeField, Range(0f, 1f)] private float _cameraIntensityScale = 1f;

        [Header("Cooldown")]
        [Tooltip("Minimum duration in seconds before this cue can be played again.")]
        [SerializeField, Min(0f)] private float _cooldownSeconds = 0.05f;

        public HapticProfileSO HapticProfile => _hapticProfile;
        public float HapticIntensityScale => _hapticIntensityScale;
        public CameraShakeProfileSO CameraShakeProfile => _cameraShakeProfile;
        public float CameraIntensityScale => _cameraIntensityScale;
        public float CooldownSeconds => _cooldownSeconds;

        public void ConfigureForTest(
            HapticProfileSO hapticProfile,
            float hapticScale,
            CameraShakeProfileSO cameraProfile,
            float cameraScale,
            float cooldown)
        {
            _hapticProfile = hapticProfile;
            _hapticIntensityScale = hapticScale;
            _cameraShakeProfile = cameraProfile;
            _cameraIntensityScale = cameraScale;
            _cooldownSeconds = cooldown;
        }
    }
}
