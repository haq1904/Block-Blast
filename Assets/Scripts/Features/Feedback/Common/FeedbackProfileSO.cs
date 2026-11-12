using BlockBlast.Core.Feedback;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Common
{
    /// <summary>
    /// Reusable configuration asset composing haptic and camera shake feedback for a gameplay moment.
    /// Stateless data asset; runtime timestamps are tracked by FeedbackProfilePlayer.
    /// </summary>
    [CreateAssetMenu(fileName = "Feedback_New", menuName = "BlockBlast/Feedback/Profile")]
    public sealed class FeedbackProfileSO : ScriptableObject
    {
        [Header("Haptics")]
        [SerializeField] private HapticFeedbackConfig _haptic = new HapticFeedbackConfig();

        [Header("Camera Shake")]
        [SerializeField] private CameraShakeFeedbackConfig _cameraShake = new CameraShakeFeedbackConfig();

        [Header("Cooldown")]
        [Tooltip("Minimum duration in seconds before this profile can be played again.")]
        [SerializeField, Min(0f)] private float _cooldownSeconds = 0.05f;

        public HapticFeedbackConfig Haptic => _haptic;
        public CameraShakeFeedbackConfig CameraShake => _cameraShake;
        public float CooldownSeconds => Mathf.Max(0f, _cooldownSeconds);

        public void ConfigureForTest(
            HapticFeedbackConfig haptic,
            CameraShakeFeedbackConfig cameraShake,
            float cooldownSeconds)
        {
            _haptic = haptic ?? new HapticFeedbackConfig();
            _cameraShake = cameraShake ?? new CameraShakeFeedbackConfig();
            _cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
        }
    }
}
