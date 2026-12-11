using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "SwayOscillationWorldMotion", menuName = "BlockBlast/World Decor/Motions/Sway Oscillation")]
    public sealed class SwayOscillationWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Sway Oscillation")]
        [SerializeField] private Vector3 _axisMask = new Vector3(0f, 0f, 1f);
        [Range(1f, 45f)] [SerializeField] private float _peakAngleDegrees = 10f;
        [Range(1, 5)] [SerializeField] private int _oscillationHalfCycles = 3;
        [Min(0.15f)] [SerializeField] private float _duration = 0.85f;
        [SerializeField] private bool _alternateDirectionBySeed = true;

        public void Configure(
            Vector3 axisMask,
            float peakAngleDegrees,
            int oscillationHalfCycles,
            float duration,
            bool alternateDirectionBySeed = true)
        {
            _axisMask = axisMask.sqrMagnitude > 0.001f ? axisMask : Vector3.forward;
            _peakAngleDegrees = peakAngleDegrees;
            _oscillationHalfCycles = Mathf.Clamp(oscillationHalfCycles, 1, 5);
            _duration = Mathf.Max(0.15f, duration);
            _alternateDirectionBySeed = alternateDirectionBySeed;
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);
            float sign = (_alternateDirectionBySeed && (context.RandomSeed & 1) == 1) ? -1f : 1f;

            Vector3 axis = _axisMask.sqrMagnitude > 0.001f ? _axisMask.normalized : Vector3.forward;
            Quaternion baseRot = rig.CanonicalLocalRotation;
            float amp = _peakAngleDegrees * intensity;

            int steps = _oscillationHalfCycles + 1;
            float stepDuration = totalDuration / steps;

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            for (int i = 0; i < _oscillationHalfCycles; i++)
            {
                float decay = 1f - (i * 0.25f);
                float angle = amp * Mathf.Max(0.3f, decay) * sign * ((i % 2 == 0) ? 1f : -1f);
                Quaternion stepRot = baseRot * Quaternion.AngleAxis(angle, axis);
                seq.Append(target.DOLocalRotateQuaternion(stepRot, stepDuration)
                    .SetEase(i == 0 ? Ease.OutQuad : Ease.InOutSine)
                    .SetTarget(target));
            }

            seq.Append(target.DOLocalRotateQuaternion(baseRot, stepDuration)
                .SetEase(Ease.OutQuad)
                .SetTarget(target));
            ScheduleLocalBurstVfx(seq, target, poolService, stepDuration * 0.6f);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
