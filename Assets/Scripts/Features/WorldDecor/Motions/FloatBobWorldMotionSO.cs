using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "FloatBobWorldMotion", menuName = "BlockBlast/World Decor/Motions/Float Bob")]
    public sealed class FloatBobWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Float Bob")]
        [SerializeField] private float _verticalAmplitude = 0.25f;
        [Range(0f, 15f)] [SerializeField] private float _rollTiltDegrees = 4f;
        [Min(0.3f)] [SerializeField] private float _duration = 1.6f;

        public void Configure(float verticalAmplitude, float rollTiltDegrees, float duration)
        {
            _verticalAmplitude = verticalAmplitude;
            _rollTiltDegrees = Mathf.Clamp(rollTiltDegrees, 0f, 15f);
            _duration = Mathf.Max(0.3f, duration);
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);
            float halfDuration = totalDuration * 0.5f;

            Vector3 basePos = rig.CanonicalLocalPosition;
            Quaternion baseRot = rig.CanonicalLocalRotation;
            float sign = (context.RandomSeed & 1) == 1 ? -1f : 1f;
            float riseY = basePos.y + _verticalAmplitude * intensity;

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            seq.Append(target.DOLocalMoveY(riseY, halfDuration).SetEase(Ease.InOutSine).SetTarget(target));
            if (_rollTiltDegrees > 0.05f)
            {
                Quaternion tiltRot = baseRot * Quaternion.Euler(_rollTiltDegrees * 0.5f * sign, 0f, _rollTiltDegrees * sign);
                seq.Join(target.DOLocalRotateQuaternion(tiltRot, halfDuration).SetEase(Ease.InOutSine).SetTarget(target));
            }

            seq.Append(target.DOLocalMoveY(basePos.y, halfDuration).SetEase(Ease.InOutSine).SetTarget(target));
            if (_rollTiltDegrees > 0.05f)
            {
                seq.Join(target.DOLocalRotateQuaternion(baseRot, halfDuration).SetEase(Ease.InOutSine).SetTarget(target));
            }

            ScheduleLocalBurstVfx(seq, target, poolService, halfDuration);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
