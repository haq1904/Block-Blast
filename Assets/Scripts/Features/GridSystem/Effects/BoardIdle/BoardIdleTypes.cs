using System;
using UnityEngine;

/// <summary>
/// Immutable transform rig snapshot resolved once when a block cell settles on the board.
/// </summary>
public readonly struct BoardIdleCellRig
{
    public readonly Vector2Int gridPos;
    public readonly Transform root;
    public readonly Transform target;
    public readonly Vector3 restLocalPosition;
    public readonly Quaternion restLocalRotation;
    public readonly Vector3 restLocalScale;
    public readonly bool hasSeparatePivot;

    public bool IsValid => target != null;

    public BoardIdleCellRig(
        Vector2Int gridPos,
        Transform root,
        Transform target,
        Vector3 restLocalPosition,
        Quaternion restLocalRotation,
        Vector3 restLocalScale,
        bool hasSeparatePivot)
    {
        this.gridPos = gridPos;
        this.root = root;
        this.target = target;
        this.restLocalPosition = restLocalPosition;
        this.restLocalRotation = restLocalRotation;
        this.restLocalScale = restLocalScale;
        this.hasSeparatePivot = hasSeparatePivot;
    }
}

/// <summary>
/// Runtime playback context passed into stateless BoardIdleAnimationSO instances.
/// </summary>
public readonly struct BoardIdleContext
{
    public readonly Vector3 worldTargetDirection;
    public readonly float startDelay;
    public readonly float durationScale;

    public static BoardIdleContext Default => new BoardIdleContext(Vector3.zero, 0f, 1f);

    public BoardIdleContext(Vector3 worldTargetDirection, float startDelay = 0f, float durationScale = 1f)
    {
        this.worldTargetDirection = worldTargetDirection;
        this.startDelay = Mathf.Max(0f, startDelay);
        this.durationScale = durationScale > 0.01f ? durationScale : 1f;
    }
}

/// <summary>
/// Weighted pool item binding a display label, animation strategy, and selection weight.
/// </summary>
[Serializable]
public class WeightedBoardIdleEntry
{
    [Tooltip("Optional label for Inspector organization.")]
    public string label;

    [Tooltip("Stateless idle animation strategy asset.")]
    public BoardIdleAnimationSO animation;

    [Range(0, 100)]
    [Tooltip("Relative selection weight within this pool.")]
    public int weight = 25;
}

/// <summary>
/// Inspector settings controlling smooth look-toward-dragged-piece reactions for idle cells.
/// </summary>
[Serializable]
public class FollowDragIdleSettings
{
    [Tooltip("If true, idle blocks near the dragged piece tilt gently toward it.")]
    public bool enabled = true;

    [Tooltip("When true, only animates blocks that expose an AnimationPivot child (recommended for Pet rigs).")]
    public bool requireSeparatePivot = false;

    [Range(0.5f, 6f)]
    [Tooltip("World-space radius around the dragged piece that triggers idle look reactions.")]
    public float radius = 3.0f;

    [Range(1f, 25f)]
    [Tooltip("Maximum tilt angle in degrees toward the dragged piece.")]
    public float maxTiltAngle = 10f;

    [Range(2f, 30f)]
    [Tooltip("Angular interpolation speed when tracking the dragged piece.")]
    public float followSharpness = 12f;

    [Range(2f, 30f)]
    [Tooltip("Angular interpolation speed when returning to rest after drag ends.")]
    public float returnSharpness = 14f;
}
