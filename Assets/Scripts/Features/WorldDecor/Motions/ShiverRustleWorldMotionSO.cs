using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "ShiverRustleWorldMotion", menuName = "BlockBlast/World Decor/Motions/Shiver Rustle")]
    public sealed class ShiverRustleWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Shiver & Rustle")]
        [Range(0.5f, 20f)] [SerializeField] private float _rustleAngleDegrees = 5f;
        [Range(0f, 0.25f)] [SerializeField] private float _positionJitter = 0.05f;
        [Range(2, 8)] [SerializeField] private int _burstCount = 5;
        [Min(0.15f)] [SerializeField] private float _duration = 0.48f;

        public void Configure(
            float rustleAngleDegrees,
            float positionJitter,
            int burstCount,
            float duration)
        {
            _rustleAngleDegrees = Mathf.Clamp(rustleAngleDegrees, 0.5f, 20f);
            _positionJitter = Mathf.Clamp(positionJitter, 0f, 0.25f);
            _burstCount = Mathf.Clamp(burstCount, 2, 8);
            _duration = Mathf.Max(0.15f, duration);
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);
            float stepTime = totalDuration / (_burstCount + 1);
            float ampAngle = _rustleAngleDegrees * intensity;
            float ampPos = _positionJitter * intensity;

            Vector3 basePos = rig.CanonicalLocalPosition;
            Quaternion baseRot = rig.CanonicalLocalRotation;
            float sign = (context.RandomSeed & 1) == 1 ? -1f : 1f;

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            for (int i = 0; i < _burstCount; i++)
            {
                float decay = 1f - (float)i / _burstCount;
                float dir = ((i % 2 == 0) ? 1f : -1f) * sign;
                Quaternion rot = baseRot * Quaternion.Euler(
                    ampAngle * 0.4f * decay * dir,
                    ampAngle * 0.3f * decay * -dir,
                    ampAngle * decay * dir);

                seq.Append(target.DOLocalRotateQuaternion(rot, stepTime).SetEase(Ease.Linear).SetTarget(target));
                if (ampPos > 0.001f)
                {
                    Vector3 offsetPos = basePos + new Vector3(ampPos * decay * dir, 0f, ampPos * 0.5f * decay * -dir);
                    seq.Join(target.DOLocalMove(offsetPos, stepTime).SetEase(Ease.Linear).SetTarget(target));
                }
            }

            seq.Append(target.DOLocalRotateQuaternion(baseRot, stepTime).SetEase(Ease.OutQuad).SetTarget(target));
            if (ampPos > 0.001f)
            {
                seq.Join(target.DOLocalMove(basePos, stepTime).SetEase(Ease.OutQuad).SetTarget(target));
            }

            ScheduleLocalBurstVfx(seq, target, poolService, stepTime);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
