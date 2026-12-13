using System;
using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(fileName = "Anim_InPlaceInertiaSpin", menuName = "Block Blast/Theme Transitions/In-Place Inertia Spin")]
public sealed class InPlaceInertiaSpinThemeAnimationSO : TrayThemeTransitionAnimationSO
{
    [Header("Crisp In-Place Spin")]
    [Tooltip("Duration of the primary crisp spin.")]
    [Min(0.08f)] public float spinDuration = 0.34f;

    [Tooltip("Easing curve for the primary spin.")]
    public Ease spinEase = Ease.OutCubic;

    [Tooltip("Normalized spin time (0..1) at which old theme cells swap to new theme cells.")]
    [Range(0.05f, 0.85f)] public float swapNormalizedSpinTime = 0.35f;

    [Header("Inertia Settle")]
    [Tooltip("Degrees to overshoot past 0 before settling back naturally.")]
    [Range(0f, 35f)] public float inertiaOvershootDegrees = 14f;

    [Tooltip("Duration of the settle-back motion from overshoot to 0 degrees.")]
    [Min(0.04f)] public float settleBackDuration = 0.16f;

    [Tooltip("Easing curve for the inertia settle-back.")]
    public Ease settleBackEase = Ease.OutQuad;

    [Header("Subtle Scale Punch")]
    [Tooltip("Peak scale multiplier applied during the spin.")]
    public Vector3 spinPeakScaleMultiplier = new Vector3(1.06f, 1.06f, 1.06f);

    private const float SettleTargetDegrees = 360f;

    public override float TotalBaseDuration => spinDuration + settleBackDuration;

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
        float overshootSpin = SettleTargetDegrees + inertiaOvershootDegrees;
        float swapTime = delay + spinDuration * swapNormalizedSpinTime;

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

        seq.Append(target.DOLocalRotate(
            new Vector3(0f, overshootSpin, 0f),
            spinDuration,
            RotateMode.FastBeyond360).SetEase(spinEase));
        seq.Join(target.DOScale(Vector3.Scale(canonicalLocalScale, spinPeakScaleMultiplier), spinDuration * 0.45f)
            .SetEase(Ease.OutQuad));

        seq.InsertCallback(swapTime, SwapOnce);

        seq.Append(target.DOLocalRotate(
            new Vector3(0f, SettleTargetDegrees, 0f),
            settleBackDuration,
            RotateMode.FastBeyond360).SetEase(settleBackEase));
        seq.Join(target.DOScale(canonicalLocalScale, settleBackDuration).SetEase(Ease.OutQuad));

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
