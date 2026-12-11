using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "HopCheerWorldMotion", menuName = "BlockBlast/World Decor/Motions/Hop Cheer")]
    public sealed class HopCheerWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Hop & Squash-Stretch")]
        [Min(0.05f)] [SerializeField] private float _hopHeight = 0.65f;
        [Range(0.55f, 0.98f)] [SerializeField] private float _anticipationSquashY = 0.84f;
        [Range(-45f, 45f)] [SerializeField] private float _airTiltDegrees = 14f;
        [Min(0.2f)] [SerializeField] private float _duration = 0.75f;

        public void Configure(
            float hopHeight,
            float duration,
            float anticipationSquashY = 0.84f,
            float airTiltDegrees = 14f)
        {
            _hopHeight = Mathf.Max(0.05f, hopHeight);
            _duration = Mathf.Max(0.2f, duration);
            _anticipationSquashY = Mathf.Clamp(anticipationSquashY, 0.55f, 0.98f);
            _airTiltDegrees = airTiltDegrees;
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);

            float tAnticipate = totalDuration * 0.16f;
            float tUp = totalDuration * 0.34f;
            float tDown = totalDuration * 0.32f;
            float tSettle = totalDuration * 0.18f;

            Vector3 basePos = rig.CanonicalLocalPosition;
            Quaternion baseRot = rig.CanonicalLocalRotation;
            Vector3 baseScale = rig.CanonicalLocalScale;

            float xzSquash = 1f + (1f - _anticipationSquashY) * 0.55f * intensity;
            float ySquash = Mathf.Max(0.55f, 1f - (1f - _anticipationSquashY) * intensity);
            Vector3 squashScale = new Vector3(baseScale.x * xzSquash, baseScale.y * ySquash, baseScale.z * xzSquash);
            Vector3 stretchScale = new Vector3(baseScale.x * 0.92f, baseScale.y * (1f + 0.12f * intensity), baseScale.z * 0.92f);

            float jumpHeight = _hopHeight * intensity;
            float tiltSign = (context.RandomSeed & 1) == 1 ? -1f : 1f;
            Quaternion airRot = baseRot * Quaternion.Euler(0f, _airTiltDegrees * tiltSign, _airTiltDegrees * 0.35f * tiltSign);

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            // 1. Anticipation squash
            seq.Append(target.DOScale(squashScale, tAnticipate).SetEase(Ease.OutQuad).SetTarget(target));

            // 2. Leap upward with stretch and playful tilt
            seq.Append(target.DOLocalMoveY(basePos.y + jumpHeight, tUp).SetEase(Ease.OutQuad).SetTarget(target));
            seq.Join(target.DOScale(stretchScale, tUp).SetEase(Ease.OutQuad).SetTarget(target));
            seq.Join(target.DOLocalRotateQuaternion(airRot, tUp).SetEase(Ease.OutSine).SetTarget(target));

            // 3. Fall back to ground and land squash
            seq.Append(target.DOLocalMoveY(basePos.y, tDown).SetEase(Ease.InQuad).SetTarget(target));
            seq.Join(target.DOLocalRotateQuaternion(baseRot, tDown).SetEase(Ease.InSine).SetTarget(target));
            seq.Join(target.DOScale(squashScale, tDown).SetEase(Ease.InQuad).SetTarget(target));

            // 4. Settle back to canonical
            seq.Append(target.DOScale(baseScale, tSettle).SetEase(Ease.OutBack).SetTarget(target));

            ScheduleLocalBurstVfx(seq, target, poolService, tAnticipate + tUp);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
