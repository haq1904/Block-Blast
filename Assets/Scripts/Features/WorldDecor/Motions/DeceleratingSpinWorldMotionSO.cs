using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "DeceleratingSpinWorldMotion", menuName = "BlockBlast/World Decor/Motions/Decelerating Spin")]
    public sealed class DeceleratingSpinWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Decelerating Spin")]
        [SerializeField] private Vector3 _spinAxis = Vector3.up;
        [SerializeField] private float _spinDegrees = 360f;
        [Min(0.2f)] [SerializeField] private float _duration = 1.05f;
        [SerializeField] private Ease _spinEase = Ease.OutQuart;
        [Range(1f, 1.5f)] [SerializeField] private float _popScaleMultiplier = 1.12f;
        [SerializeField] private bool _alternateDirectionBySeed = true;

        public void Configure(
            float spinDegrees,
            float duration,
            float popScaleMultiplier = 1.12f,
            Vector3? spinAxis = null,
            Ease spinEase = Ease.OutQuart,
            bool alternateDirectionBySeed = true)
        {
            _spinDegrees = spinDegrees;
            _duration = Mathf.Max(0.2f, duration);
            _popScaleMultiplier = Mathf.Max(1f, popScaleMultiplier);
            _spinAxis = spinAxis ?? Vector3.up;
            _spinEase = spinEase;
            _alternateDirectionBySeed = alternateDirectionBySeed;
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);
            float dir = (_alternateDirectionBySeed && (context.RandomSeed & 1) == 1) ? -1f : 1f;

            Vector3 axis = _spinAxis.sqrMagnitude > 0.001f ? _spinAxis.normalized : Vector3.up;
            Vector3 targetEuler = rig.CanonicalLocalRotation.eulerAngles + axis * (_spinDegrees * dir);

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            seq.Join(target.DOLocalRotate(targetEuler, totalDuration, RotateMode.FastBeyond360)
                .SetEase(_spinEase)
                .SetTarget(target));

            if (_popScaleMultiplier > 1.01f)
            {
                Vector3 popScale = rig.CanonicalLocalScale * (1f + (_popScaleMultiplier - 1f) * intensity);
                Sequence popSeq = DOTween.Sequence();
                popSeq.SetTarget(target);
                popSeq.SetLink(target.gameObject, LinkBehaviour.KillOnDisable);
                popSeq.Append(target.DOScale(popScale, totalDuration * 0.28f).SetEase(Ease.OutQuad).SetTarget(target));
                popSeq.Append(target.DOScale(rig.CanonicalLocalScale, totalDuration * 0.72f).SetEase(Ease.OutBack).SetTarget(target));
                seq.Join(popSeq);
            }

            ScheduleLocalBurstVfx(seq, target, poolService, totalDuration * 0.25f);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
