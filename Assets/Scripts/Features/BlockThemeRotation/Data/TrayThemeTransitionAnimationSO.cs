using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Stateless ScriptableObject strategy defining a 3D tray block animation
/// used when rotating block themes.
/// </summary>
public abstract class TrayThemeTransitionAnimationSO : ScriptableObject
{
    public abstract float TotalBaseDuration { get; }

    public abstract Sequence Play(
        Transform target,
        int orderIndex,
        float slotStagger,
        Vector3 trayPos,
        Vector3 canonicalScale,
        Action onSwapVisuals,
        Action onComplete);
}
