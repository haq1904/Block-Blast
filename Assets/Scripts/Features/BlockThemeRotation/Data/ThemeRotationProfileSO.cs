using System;
using UnityEngine;

public enum ThemeRotationStartTiming
{
    AfterPlacement = 0,
    AfterClearVisuals = 1
}

[Serializable]
public struct ThemeRotationEntry
{
    [Tooltip("Block theme ScriptableObject candidate.")]
    public BlockTypeSO theme;

    [Tooltip("Relative selection weight for random picking.")]
    [Min(1)] public int weight;
}

[CreateAssetMenu(fileName = "DefaultThemeRotationProfile", menuName = "Block Blast/Theme Rotation Profile")]
public sealed class ThemeRotationProfileSO : ScriptableObject
{
    [Tooltip("Master switch for rotating block themes on board all-clear.")]
    public bool enabled = true;

    [Tooltip("Exclude only the currently active theme when picking the next theme.")]
    public bool avoidImmediateRepeat = true;

    [Tooltip("Controls when tray theme rotation starts after an all-clear placement.")]
    public ThemeRotationStartTiming startTiming = ThemeRotationStartTiming.AfterPlacement;

    [Tooltip("Candidate block themes and their selection weights.")]
    public ThemeRotationEntry[] entries;

    [Tooltip("Presentation configuration for tray animations and feedback.")]
    public ThemeTransitionSO transition;
}
