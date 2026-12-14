using System;
using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(fileName = "Anim_JumpSpinY", menuName = "Block Blast/Theme Transitions/Jump Spin Y")]
public sealed class JumpSpinYThemeAnimationSO : TrayThemeTransitionAnimationSO
{
    [Header("Jump")]
    [Tooltip("Total duration in seconds for anticipation, jump flight, spin, and landing settle.")]
    [Min(0.12f)] public float totalDuration = 0.75f;

    [Tooltip("World-space peak height above tray position when jumpHeightCurve reaches 1.")]
    [Min(0.1f)] public float jumpHeight = 1.35f;

    [Tooltip("Normalized 0..1 height curve over totalDuration (flat start = anticipation, peak = apex, flat end = landing settle).")]
    public AnimationCurve jumpHeightCurve = CreateDefaultJumpHeightCurve();

    [Tooltip("Volume-preserving squash-and-stretch intensity for anticipation, flight stretch, and landing impact (0 = disabled).")]
    [Range(0f, 0.35f)] public float squashStrength = 0.14f;

    [Header("Spin & Theme Swap")]
    [Tooltip("Normalized 0..1 Y-spin progress curve synced with jump flight and smooth landing deceleration.")]
    public AnimationCurve spinCurve = CreateDefaultSpinCurve();

    [Tooltip("Optional gentle overshoot past 360 degrees at landing that settles back smoothly to 360 (0 = disabled).")]
    [Range(0f, 20f)] public float landingOvershootDegrees = 5f;

    [Tooltip("Normalized time (0..1) of totalDuration when old theme cells swap to new theme cells.")]
    [Range(0.05f, 0.85f)] public float swapNormalizedTime = 0.30f;

    private const float TotalSpinDegrees = 360f;
    private const float LandingSquashPeakRatio = 0.35f;

    public override float TotalBaseDuration => Mathf.Max(0.12f, totalDuration);

    public static AnimationCurve CreateDefaultJumpHeightCurve()
    {
        return new AnimationCurve(
            new Keyframe(0.00f, 0f, 0f, 0f),
            new Keyframe(0.09f, 0f, 0f, 5.5f),
            new Keyframe(0.41f, 1f, 0f, 0f),
            new Keyframe(0.73f, 0f, -5.5f, 0f),
            new Keyframe(1.00f, 0f, 0f, 0f));
    }

    public static AnimationCurve CreateDefaultSpinCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.2f),
            new Keyframe(0.55f, 0.80f, 0.85f, 0.85f),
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
        float duration = TotalBaseDuration;
        float swapTime = delay + duration * Mathf.Clamp(swapNormalizedTime, 0.05f, 0.85f);
        float parentScaleY = (target.parent != null && Mathf.Abs(target.parent.lossyScale.y) > 0.0001f)
            ? Mathf.Abs(target.parent.lossyScale.y)
            : 1f;
        float localPeakHeight = jumpHeight / parentScaleY;

        AnimationCurve activeHeightCurve = HasValidCurve(jumpHeightCurve) ? jumpHeightCurve : CreateDefaultJumpHeightCurve();
        AnimationCurve activeSpinCurve = HasValidCurve(spinCurve) ? spinCurve : CreateDefaultSpinCurve();
        ResolveAirborneWindow(activeHeightCurve, out float takeoffT, out float landT);

        float squash = Mathf.Clamp(squashStrength, 0f, 0.35f);
        float overshoot = Mathf.Max(0f, landingOvershootDegrees);
        float progress = 0f;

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

        seq.Append(DOTween.To(
            () => progress,
            u =>
            {
                progress = u;
                if (target == null) return;

                float normalizedHeight = Mathf.Max(0f, activeHeightCurve.Evaluate(u));
                target.localPosition = new Vector3(
                    canonicalLocalPos.x,
                    canonicalLocalPos.y + normalizedHeight * localPeakHeight,
                    canonicalLocalPos.z);

                if (squash > 0.001f)
                {
                    float verticalDelta = EvaluateVerticalScaleDelta(u, takeoffT, landT, squash);
                    float scaleY = Mathf.Max(0.25f, 1f + verticalDelta);
                    float scaleXZ = Mathf.Max(0.25f, 1f - verticalDelta * 0.65f);
                    target.localScale = new Vector3(
                        canonicalLocalScale.x * scaleXZ,
                        canonicalLocalScale.y * scaleY,
                        canonicalLocalScale.z * scaleXZ);
                }

                float angle = EvaluateSpinAngle(u, takeoffT, landT, overshoot, activeSpinCurve);
                target.localRotation = Quaternion.Euler(0f, angle, 0f);
            },
            1f,
            duration).SetEase(Ease.Linear));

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

    private static bool HasValidCurve(AnimationCurve curve)
    {
        return curve != null && curve.length >= 2;
    }

    private static void ResolveAirborneWindow(AnimationCurve heightCurve, out float takeoffT, out float landT)
    {
        const int samples = 40;
        const float heightThreshold = 0.015f;
        float first = -1f;
        float last = -1f;

        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            if (heightCurve.Evaluate(t) > heightThreshold)
            {
                if (first < 0f) first = Mathf.Max(0f, (i - 1) / (float)samples);
                last = Mathf.Min(1f, (i + 1) / (float)samples);
            }
        }

        if (first < 0f || last <= first + 0.05f)
        {
            takeoffT = 0.09f;
            landT = 0.73f;
            return;
        }

        takeoffT = first;
        landT = last;
    }

    private static float EvaluateVerticalScaleDelta(float u, float takeoffT, float landT, float squash)
    {
        if (takeoffT > 0.01f && u < takeoffT)
        {
            float p = Mathf.Clamp01(u / takeoffT);
            return -squash * Mathf.Sin(p * Mathf.PI * 0.5f);
        }

        if (u < landT)
        {
            float airU = Mathf.Clamp01((u - takeoffT) / Mathf.Max(0.01f, landT - takeoffT));
            float startDelta = takeoffT > 0.01f ? -squash : 0f;
            float stretchPeak = squash * 0.35f;
            if (airU < 0.25f)
            {
                return Mathf.Lerp(startDelta, stretchPeak, Mathf.SmoothStep(0f, 1f, airU / 0.25f));
            }
            return Mathf.Lerp(stretchPeak, 0f, Mathf.SmoothStep(0f, 1f, (airU - 0.25f) / 0.75f));
        }

        float landingSpan = 1f - landT;
        if (landingSpan <= 0.01f) return 0f;

        float landU = Mathf.Clamp01((u - landT) / landingSpan);
        float impactSquash = -squash * 0.75f;
        if (landU < LandingSquashPeakRatio)
        {
            float p = landU / LandingSquashPeakRatio;
            return impactSquash * Mathf.Sin(p * Mathf.PI * 0.5f);
        }

        float recoverU = (landU - LandingSquashPeakRatio) / (1f - LandingSquashPeakRatio);
        return Mathf.Lerp(impactSquash, 0f, Mathf.SmoothStep(0f, 1f, recoverU));
    }

    private static float EvaluateSpinAngle(
        float u,
        float takeoffT,
        float landT,
        float overshoot,
        AnimationCurve activeSpinCurve)
    {
        if (u <= takeoffT) return 0f;

        float landingSpan = 1f - landT;
        bool useLandingSettle = overshoot > 0.01f && landingSpan > 0.02f;

        if (!useLandingSettle)
        {
            float spinU = Mathf.Clamp01((u - takeoffT) / Mathf.Max(0.01f, 1f - takeoffT));
            return activeSpinCurve.Evaluate(spinU) * TotalSpinDegrees;
        }

        float spinPeakU = landT + landingSpan * LandingSquashPeakRatio;
        float peakAngle = TotalSpinDegrees + overshoot;

        if (u <= spinPeakU)
        {
            float spinU = Mathf.Clamp01((u - takeoffT) / Mathf.Max(0.01f, spinPeakU - takeoffT));
            return activeSpinCurve.Evaluate(spinU) * peakAngle;
        }

        float settleU = Mathf.Clamp01((u - spinPeakU) / Mathf.Max(0.01f, 1f - spinPeakU));
        float smoothSettle = 0.5f - 0.5f * Mathf.Cos(settleU * Mathf.PI); // InOutSine
        return Mathf.Lerp(peakAngle, TotalSpinDegrees, smoothSettle);
    }
}
