using Unity.Cinemachine;
using UnityEngine;

namespace BlockBlast.Integrations.Cinemachine
{
    /// <summary>
    /// Lifecycle-safe external impulse listener that unapplies impulse offsets cleanly during Update,
    /// OnDisable, and OnDestroy, preserving canonical camera transform poses owned by external systems.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("BlockBlast/Cinemachine/Safe External Impulse Listener")]
    public class CinemachineSafeExternalImpulseListener : MonoBehaviour
    {
        private Vector3 _lastPositionDelta = Vector3.zero;
        private Quaternion _lastRotationDelta = Quaternion.identity;

        [Tooltip("Impulse events on channels not included in the mask will be ignored.")]
        [CinemachineImpulseChannelProperty]
        public int ChannelMask = CinemachineCameraShakeBackend.FeedbackImpulseChannel;

        [Tooltip("Gain to apply to the Impulse signal. 1 is normal strength. Setting this to 0 completely mutes the signal.")]
        public float Gain = 1f;

        [Tooltip("Enable this to perform distance calculation in 2D (ignore Z)")]
        public bool Use2DDistance;

        [Tooltip("Enable this to process all impulse signals in camera space")]
        public bool UseLocalSpace = true;

        [Tooltip("This controls the secondary reaction of the listener to the incoming impulse.")]
        public CinemachineImpulseListener.ImpulseReaction ReactionSettings = new CinemachineImpulseListener.ImpulseReaction
        {
            AmplitudeGain = 1f,
            FrequencyGain = 1f,
            Duration = 0f
        };

        public Vector3 LastPositionDelta => _lastPositionDelta;
        public Quaternion LastRotationDelta => _lastRotationDelta;

        private void OnEnable()
        {
            _lastPositionDelta = Vector3.zero;
            _lastRotationDelta = Quaternion.identity;
        }

        private void Update()
        {
            RemoveLastAppliedOffset();
        }

        private void LateUpdate()
        {
            if (CinemachineImpulseManager.Instance == null)
            {
                return;
            }

            bool haveImpulse = CinemachineImpulseManager.Instance.GetImpulseAt(
                transform.position, Use2DDistance, ChannelMask,
                out Vector3 impulsePos, out Quaternion impulseRot);

            bool haveReaction = ReactionSettings.GetReaction(
                Time.deltaTime, impulsePos, out var reactionPos, out var reactionRot);

            if (haveImpulse)
            {
                impulseRot = Quaternion.SlerpUnclamped(Quaternion.identity, impulseRot, Gain);
                impulsePos *= Gain;
            }

            if (haveReaction)
            {
                impulsePos += reactionPos;
                impulseRot *= reactionRot;
            }

            if (haveImpulse || haveReaction)
            {
                if (UseLocalSpace)
                {
                    impulsePos = transform.rotation * impulsePos;
                }

                transform.position += impulsePos;
                transform.rotation *= impulseRot;

                _lastPositionDelta = impulsePos;
                _lastRotationDelta = impulseRot;
            }
        }

        private void OnDisable()
        {
            RemoveLastAppliedOffset();
        }

        private void OnDestroy()
        {
            RemoveLastAppliedOffset();
        }

        public void RemoveLastAppliedOffset()
        {
            if (_lastPositionDelta.sqrMagnitude > 0f || _lastRotationDelta != Quaternion.identity)
            {
                transform.position -= _lastPositionDelta;
                transform.rotation *= Quaternion.Inverse(_lastRotationDelta);
                _lastPositionDelta = Vector3.zero;
                _lastRotationDelta = Quaternion.identity;
            }
        }
    }
}
