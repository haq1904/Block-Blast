using System;
using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(fileName = "Anim_InPlaceInertiaSpin", menuName = "Block Blast/Theme Transitions/In-Place Inertia Spin")]
public sealed class InPlaceInertiaSpinThemeAnimationSO : TrayThemeTransitionAnimationSO
{
    [Header("Crisp In-Place Spin")]
    [Tooltip("Duration of the primary 360-degree spin plus inertia coast.")]
    [Min(0.08f)] public float spinDuration = 0.42f;

    [Tooltip("Normalized 0..1 spin progress curve controlling launch speed and smooth tail deceleration.")]
    public AnimationCurve spinCurve = CreateDefaultSpinCurve();

    [Tooltip("Normalized spin time (0..1) at which old theme cells swap to new theme cells.")]
    [Range(0.05f, 0.85f)] public float swapNormalizedSpinTime = 0.35f;

    [Header("Inertia Settle")]
    [Tooltip("Degrees to coast past 360 before settling back smoothly (0 = pure deceleration without overshoot).")]
    [Range(0f, 35f)] public float inertiaOvershootDegrees = 8f;

    [Tooltip("Duration of the smooth settle-back motion from overshoot to 360 degrees.")]
    [Min(0f)] public float settleBackDuration = 0.18f;

    [Tooltip("Easing curve for the inertia settle-back (InOutSine keeps velocity smooth across direction reversal).")]
    public Ease settleBackEase = Ease.InOutSine;

    [Header("Subtle Scale Punch")]
    [Tooltip("Peak scale multiplier applied near the swap climax.")]
    public Vector3 spinPeakScaleMultiplier = new Vector3(1.06f, 1.06f, 1.06f);

    [Tooltip("Normalized spin time (0..1) when scale reaches its peak before smoothly easing back to rest.")]
    [Range(0.15f, 0.75f)] public float scalePeakNormalizedTime = 0.35f;

    private const float SettleTargetDegrees = 360f;

    private bool HasInertiaSettle => inertiaOvershootDegrees > 0.01f && settleBackDuration > 0.001f;

    public override float TotalBaseDuration => spinDuration + (HasInertiaSettle ? settleBackDuration : 0f);

    public static AnimationCurve CreateDefaultSpinCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.8f),
            new Keyframe(0.55f, 0.86f, 0.65f, 0.65f),
            new Keyframe(1f, 1f, 0f, 0f));
    }

    public override Sequence Play(
        Transform target,
        float startDelay,
        Vector3 canonicalLocalPos,
        Vector3 canonicalLocalScale,
        Action onSwapVisuals,
        Action onComplete)
    {
        if (target == null)
        {
            onSwapVisuals?.Invoke();
            onComplete?.Invoke();
            return null;
        }

        target.DOKill();
        target.localPosition = canonicalLocalPos;
        target.localScale = canonicalLocalScale;
        target.localRotation = Quaternion.identity;

        float delay = Mathf.Max(0f, startDelay);
        bool useSettle = HasInertiaSettle;
        float primaryTargetDegrees = SettleTargetDegrees + (useSettle ? inertiaOvershootDegrees : 0f);
        float swapTime = delay + spinDuration * swapNormalizedSpinTime;
        float totalDuration = TotalBaseDuration;
        float scaleUpDuration = Mathf.Clamp(spinDuration * scalePeakNormalizedTime, 0.04f, spinDuration);
        float scaleDownDuration = Mathf.Max(0.04f, totalDuration - scaleUpDuration);
        float currentAngle = 0f;

        bool swapped = false;
        void SwapOnce()
        {
            if (swapped) return;
            swapped = true;
            onSwapVisuals?.Invoke();
        }

        Sequence seq = DOTween.Sequence();
        seq.SetTarget(target);
        seq.SetLink(target.gameObject, LinkBehaviour.KillOnDisable);

        if (delay > 0f)
        {
            seq.AppendInterval(delay);
        }

        // Continuous scalar angle avoids Unity Euler wrapping (e.g. 368 -> 8 -> +352 jump) on chained tweens.
        Tweener primarySpin = DOTween.To(
            () => currentAngle,
            angle =>
            {
                currentAngle = angle;
                if (target != null)
                {
                    target.localRotation = Quaternion.Euler(0f, angle, 0f);
                }
            },
            primaryTargetDegrees,
            spinDuration);

        if (spinCurve != null && spinCurve.length >= 2)
        {
            primarySpin.SetEase(spinCurve);
        }
        else
        {
            primarySpin.SetEase(Ease.OutQuart);
        }

        seq.Append(primarySpin);

        if (useSettle)
        {
            seq.Append(DOTween.To(
                () => currentAngle,
                angle =>
                {
                    currentAngle = angle;
                    if (target != null)
                    {
                        target.localRotation = Quaternion.Euler(0f, angle, 0f);
                    }
                },
                SettleTargetDegrees,
                settleBackDuration).SetEase(settleBackEase));
        }

        seq.Insert(delay, target.DOScale(Vector3.Scale(canonicalLocalScale, spinPeakScaleMultiplier), scaleUpDuration)
            .SetEase(Ease.OutQuad));
        seq.Insert(delay + scaleUpDuration, target.DOScale(canonicalLocalScale, scaleDownDuration)
            .SetEase(Ease.OutCubic));

        seq.InsertCallback(swapTime, SwapOnce);

        bool completed = false;
        void FinishOnce(bool resetTransform)
        {
            if (completed) return;
            completed = true;
            if (resetTransform && target != null && target.gameObject.activeInHierarchy)
            {
                SwapOnce();
                target.localPosition = canonicalLocalPos;
                target.localScale = canonicalLocalScale;
                target.localRotation = Quaternion.identity;
            }
            onComplete?.Invoke();
        }

        seq.OnComplete(() => FinishOnce(true));
        seq.OnKill(() => FinishOnce(false));

        return seq;
    }
}
