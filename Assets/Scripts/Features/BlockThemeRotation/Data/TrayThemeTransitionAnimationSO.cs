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
        float startDelay,
        Vector3 canonicalLocalPos,
        Vector3 canonicalLocalScale,
        Action onSwapVisuals,
        Action onComplete);
}
