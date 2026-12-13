using System;
using BlockBlast.Features.Feedback.Common;
using DG.Tweening;
using UnityEngine;

public enum TrayThemeAnimationSelectionMode
{
    Single,
    RandomFromList
}

[CreateAssetMenu(fileName = "DefaultThemeTransition", menuName = "Block Blast/Theme Transition")]
public sealed class ThemeTransitionSO : ScriptableObject
{
    [Header("Slot Timing")]
    [Tooltip("Delay stagger in seconds between active tray slots.")]
    [Min(0f)] public float slotStagger = 0.06f;

    [Tooltip("Delay stagger in seconds between individual cells within each tray shape.")]
    [Min(0f)] public float cellStagger = 0f;

    [Header("Tray Animation Strategy")]
    [Tooltip("Selection mode: Single primary animation or RandomFromList.")]
    public TrayThemeAnimationSelectionMode selectionMode = TrayThemeAnimationSelectionMode.RandomFromList;

    [Tooltip("Primary tray theme transition animation (also acts as fallback).")]
    public TrayThemeTransitionAnimationSO primaryAnimation;

    [Tooltip("Pool of tray theme transition animations randomly chosen when selectionMode is RandomFromList.")]
    public TrayThemeTransitionAnimationSO[] animationPool;

    [Header("Feedback")]
    [Tooltip("Optional haptic/audio feedback profile played when theme rotation commits.")]
    public FeedbackProfileSO feedbackProfile;

    public float GetTotalDuration(int activeSlotCount, int maxCellsPerSlot = 5)
    {
        TrayThemeTransitionAnimationSO anim = ResolveMaxDurationCandidate();
        float baseDur = anim != null ? anim.TotalBaseDuration : 0f;
        int extraSlots = Mathf.Max(0, activeSlotCount - 1);
        int extraCells = Mathf.Max(0, maxCellsPerSlot - 1);
        return baseDur
             + extraSlots * Mathf.Max(0f, slotStagger)
             + extraCells * Mathf.Max(0f, cellStagger);
    }

    public TrayThemeTransitionAnimationSO ResolveAnimation()
    {
        if (selectionMode != TrayThemeAnimationSelectionMode.RandomFromList ||
            animationPool == null || animationPool.Length == 0)
        {
            return primaryAnimation;
        }

        int validCount = 0;
        for (int i = 0; i < animationPool.Length; i++)
        {
            if (animationPool[i] != null) validCount++;
        }

        if (validCount == 0) return primaryAnimation;

        int pick = UnityEngine.Random.Range(0, validCount);
        for (int i = 0; i < animationPool.Length; i++)
        {
            var candidate = animationPool[i];
            if (candidate == null) continue;
            if (pick == 0) return candidate;
            pick--;
        }

        return primaryAnimation;
    }

    public Sequence PlayTrayReskinSequence(
        TrayThemeTransitionAnimationSO animation,
        Transform target,
        int slotOrderIndex,
        int cellOrderIndex,
        Vector3 canonicalLocalPos,
        Vector3 canonicalLocalScale,
        Action onSwapVisuals,
        Action onComplete)
    {
        TrayThemeTransitionAnimationSO activeAnim = animation != null ? animation : primaryAnimation;
        if (activeAnim == null)
        {
            onSwapVisuals?.Invoke();
            onComplete?.Invoke();
            return null;
        }

        float startDelay = Mathf.Max(0, slotOrderIndex) * Mathf.Max(0f, slotStagger)
                         + Mathf.Max(0, cellOrderIndex) * Mathf.Max(0f, cellStagger);
        return activeAnim.Play(target, startDelay, canonicalLocalPos, canonicalLocalScale, onSwapVisuals, onComplete);
    }

    private TrayThemeTransitionAnimationSO ResolveMaxDurationCandidate()
    {
        TrayThemeTransitionAnimationSO best = primaryAnimation;
        if (selectionMode == TrayThemeAnimationSelectionMode.RandomFromList && animationPool != null)
        {
            for (int i = 0; i < animationPool.Length; i++)
            {
                var candidate = animationPool[i];
                if (candidate != null && (best == null || candidate.TotalBaseDuration > best.TotalBaseDuration))
                {
                    best = candidate;
                }
            }
        }
        return best;
    }
}
