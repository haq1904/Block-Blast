using System;
using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(fileName = "Anim_JumpSpinY", menuName = "Block Blast/Theme Transitions/Jump Spin Y")]
public sealed class JumpSpinYThemeAnimationSO : TrayThemeTransitionAnimationSO
{
    [Header("Jump Trajectory")]
    [Tooltip("Duration of the pre-jump crouch anticipation.")]
    [Min(0.01f)] public float anticipationDuration = 0.07f;

    [Tooltip("Scale multiplier applied during pre-jump anticipation.")]
    public Vector3 anticipationScaleMultiplier = new Vector3(1.10f, 0.84f, 1.10f);

    [Tooltip("World-space height above tray position reached at jump apex.")]
    [Min(0.1f)] public float jumpHeight = 1.35f;

    [Tooltip("Duration of the upward leap.")]
    [Min(0.05f)] public float riseDuration = 0.24f;

    [Tooltip("Duration of the downward descent.")]
    [Min(0.05f)] public float fallDuration = 0.24f;

    [Tooltip("Duration of the landing squash-and-settle.")]
    [Min(0.01f)] public float landingSettleDuration = 0.12f;

    [Tooltip("Scale multiplier applied on landing impact.")]
    public Vector3 landingSquashMultiplier = new Vector3(1.08f, 0.90f, 1.08f);

    [Header("Decelerating Y Spin")]
    [Tooltip("Decelerating ease curve for natural spin slowdown from fast launch to rest.")]
    public Ease spinEase = Ease.OutQuart;

    [Tooltip("Normalized flight time (0..1) at which old theme cells swap to new theme cells.")]
    [Range(0.05f, 0.85f)] public float swapNormalizedFlightTime = 0.28f;

    private const float TotalSpinDegrees = 360f;

    public override float TotalBaseDuration => anticipationDuration + riseDuration + fallDuration + landingSettleDuration;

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
        float flightDuration = riseDuration + fallDuration;
        float spinDuration = flightDuration + landingSettleDuration * 0.5f;
        float swapTime = delay + anticipationDuration + flightDuration * swapNormalizedFlightTime;
        float parentScaleY = (target.parent != null && Mathf.Abs(target.parent.lossyScale.y) > 0.0001f)
            ? Mathf.Abs(target.parent.lossyScale.y)
            : 1f;
        float apexLocalY = canonicalLocalPos.y + jumpHeight / parentScaleY;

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

        seq.Append(target.DOScale(Vector3.Scale(canonicalLocalScale, anticipationScaleMultiplier), anticipationDuration)
            .SetEase(Ease.OutQuad));

        float launchStart = delay + anticipationDuration;
        seq.Append(target.DOLocalMoveY(apexLocalY, riseDuration).SetEase(Ease.OutQuad));
        seq.Join(target.DOScale(canonicalLocalScale * 1.05f, riseDuration).SetEase(Ease.OutQuad));
        seq.Insert(launchStart, target.DOLocalRotate(
            new Vector3(0f, TotalSpinDegrees, 0f),
            spinDuration,
            RotateMode.FastBeyond360).SetEase(spinEase));

        seq.InsertCallback(swapTime, SwapOnce);

        seq.Append(target.DOLocalMoveY(canonicalLocalPos.y, fallDuration).SetEase(Ease.InQuad));
        seq.Append(target.DOScale(Vector3.Scale(canonicalLocalScale, landingSquashMultiplier), landingSettleDuration * 0.45f)
            .SetEase(Ease.OutQuad));
        seq.Append(target.DOScale(canonicalLocalScale, landingSettleDuration * 0.55f)
            .SetEase(Ease.OutBack));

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
