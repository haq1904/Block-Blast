using DG.Tweening;
using UnityEngine;

/// <summary>
/// Abstract stateless ScriptableObject base for idle board cell animations.
/// Strictly adheres to dotween.md and visual_effects.md (finite sequences, target linking, and canonical reset).
/// </summary>
public abstract class BoardIdleAnimationSO : ScriptableObject
{
    public const string AnimationPivotName = "AnimationPivot";

    [Header("Rig Target")]
    [Tooltip("When true, animates the 'AnimationPivot' child if present; otherwise falls back to the block root.")]
    public bool preferAnimationPivot = true;

    /// <summary>
    /// Plays a finite idle DOTween sequence on rig.target and returns the total duration in seconds (including startDelay).
    /// </summary>
    public abstract float Play(in BoardIdleCellRig rig, in BoardIdleContext context);

    /// <summary>
    /// Resolves and snapshots the rest transform for a spawned grid block once at registration time.
    /// </summary>
    public static BoardIdleCellRig ResolveRig(Vector2Int gridPos, Transform root, bool preferPivot)
    {
        if (root == null) return default;

        Transform pivot = preferPivot ? root.Find(AnimationPivotName) : null;
        Transform target = pivot != null ? pivot : root;

        return new BoardIdleCellRig(
            gridPos,
            root,
            target,
            target.localPosition,
            target.localRotation,
            target.localScale,
            pivot != null && pivot != root);
    }

    /// <summary>
    /// Immediately kills active tweens on rig.target and restores canonical rest local transforms.
    /// </summary>
    public static void KillAndRestore(in BoardIdleCellRig rig)
    {
        if (rig.target == null) return;
        rig.target.DOKill();
        RestoreTransform(rig);
    }

    /// <summary>
    /// Applies canonical rest local transforms without killing tweens (safe for OnComplete restoration).
    /// </summary>
    public static void RestoreTransform(in BoardIdleCellRig rig)
    {
        if (rig.target == null) return;
        rig.target.localPosition = rig.restLocalPosition;
        rig.target.localRotation = rig.restLocalRotation;
        rig.target.localScale = rig.restLocalScale;
    }

    /// <summary>
    /// Computes a local rotation tilting the block's +Y surface normal slightly toward a horizontal world direction.
    /// </summary>
    public static Quaternion ComputeSurfaceTiltRotation(
        in BoardIdleCellRig rig,
        Vector3 worldDirectionXZ,
        float tiltDegrees,
        float yawDegrees = 0f)
    {
        if (rig.target == null) return Quaternion.identity;

        worldDirectionXZ.y = 0f;
        if (worldDirectionXZ.sqrMagnitude < 0.0001f) return rig.restLocalRotation;

        Transform parentSpace = rig.target.parent;
        Vector3 localDir = parentSpace != null
            ? parentSpace.InverseTransformDirection(worldDirectionXZ.normalized)
            : worldDirectionXZ.normalized;

        localDir.y = 0f;
        if (localDir.sqrMagnitude < 0.0001f) return rig.restLocalRotation;
        localDir.Normalize();

        Vector3 tiltAxis = Vector3.Cross(Vector3.up, localDir);
        if (tiltAxis.sqrMagnitude < 0.0001f) return rig.restLocalRotation;
        tiltAxis.Normalize();

        Quaternion tilt = Quaternion.AngleAxis(tiltDegrees, tiltAxis);
        Quaternion yaw = Mathf.Abs(yawDegrees) > 0.001f
            ? Quaternion.AngleAxis(yawDegrees, Vector3.up)
            : Quaternion.identity;

        return tilt * rig.restLocalRotation * yaw;
    }

    /// <summary>
    /// Prepares a clean finite DOTween sequence bound to rig.target with canonical cleanup.
    /// </summary>
    protected static Sequence BeginRigSequence(
        in BoardIdleCellRig rig,
        in BoardIdleContext context,
        float additionalDelay = 0f)
    {
        KillAndRestore(rig);

        Sequence seq = DOTween.Sequence();
        seq.SetTarget(rig.target);
        seq.SetLink(rig.target.gameObject, LinkBehaviour.KillOnDisable);

        float delay = Mathf.Max(0f, context.startDelay + additionalDelay);
        if (delay > 0f)
        {
            seq.AppendInterval(delay);
        }

        return seq;
    }

    /// <summary>
    /// Ensures the sequence snaps cleanly to the exact canonical rest pose upon normal completion.
    /// </summary>
    protected static void BindRestoreOnComplete(Sequence seq, BoardIdleCellRig rig)
    {
        seq.OnComplete(() => RestoreTransform(rig));
    }
}
