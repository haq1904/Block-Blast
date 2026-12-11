using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    public enum WorldScaleBounceMode
    {
        ScaleUpThenSettle = 0,
        ScaleDownThenSettle = 1,
        SquashThenPop = 2
    }

    [CreateAssetMenu(fileName = "ScaleBounceWorldMotion", menuName = "BlockBlast/World Decor/Motions/Scale Bounce")]
    public sealed class ScaleBounceWorldMotionSO : WorldDecorMotionSO
    {
        [Header("Scale Bounce")]
        [SerializeField] private WorldScaleBounceMode _mode = WorldScaleBounceMode.ScaleUpThenSettle;
        [Range(0.25f, 2.2f)] [SerializeField] private float _primaryScaleFactor = 1.18f;
        [Range(0.4f, 1.5f)] [SerializeField] private float _squashXZFactor = 1.12f;
        [Min(0.1f)] [SerializeField] private float _duration = 0.55f;
        [SerializeField] private Ease _riseEase = Ease.OutQuad;
        [SerializeField] private Ease _settleEase = Ease.OutBack;

        public void Configure(
            WorldScaleBounceMode mode,
            float primaryScaleFactor,
            float duration,
            float squashXZFactor = 1.12f,
            Ease riseEase = Ease.OutQuad,
            Ease settleEase = Ease.OutBack)
        {
            _mode = mode;
            _primaryScaleFactor = primaryScaleFactor;
            _squashXZFactor = squashXZFactor;
            _duration = Mathf.Max(0.1f, duration);
            _riseEase = riseEase;
            _settleEase = settleEase;
        }

        public override float Play(in WorldDecorRig rig, in WorldMotionContext context, IPoolService poolService = null)
        {
            if (!rig.IsValid) return 0f;

            float totalDuration = ResolveDuration(_duration, in context);
            float intensity = ResolveIntensity(in context);
            float riseDuration = totalDuration * 0.36f;
            float settleDuration = totalDuration * 0.64f;

            Vector3 canonical = rig.CanonicalLocalScale;
            Vector3 peakScale;
            switch (_mode)
            {
                case WorldScaleBounceMode.ScaleDownThenSettle:
                    float downDelta = Mathf.Max(0.25f, 1f - (1f - _primaryScaleFactor) * intensity);
                    peakScale = canonical * downDelta;
                    break;
                case WorldScaleBounceMode.SquashThenPop:
                    float yFactor = Mathf.Max(0.4f, 1f - (1f - _primaryScaleFactor) * intensity);
                    float xzFactor = 1f + (_squashXZFactor - 1f) * intensity;
                    peakScale = new Vector3(canonical.x * xzFactor, canonical.y * yFactor, canonical.z * xzFactor);
                    break;
                default:
                    float upDelta = 1f + (_primaryScaleFactor - 1f) * intensity;
                    peakScale = canonical * upDelta;
                    break;
            }

            Sequence seq = BeginRigSequence(in rig);
            Transform target = rig.Target;
            WorldDecorRig capturedRig = rig;

            seq.Append(target.DOScale(peakScale, riseDuration).SetEase(_riseEase).SetTarget(target));
            seq.Append(target.DOScale(canonical, settleDuration).SetEase(_settleEase).SetTarget(target));
            ScheduleLocalBurstVfx(seq, target, poolService, riseDuration);
            seq.OnComplete(() => RestoreTransform(in capturedRig));
            return totalDuration;
        }
    }
}
