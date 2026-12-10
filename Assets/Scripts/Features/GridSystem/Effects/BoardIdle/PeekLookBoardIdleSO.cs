using DG.Tweening;
using UnityEngine;

/// <summary>
/// Curious peek & look micro-fidget: turns left (~16 deg), pauses briefly, glances right, then settles straight.
/// Ideal for AnimationPivot rigs such as Pet blocks.
/// </summary>
[CreateAssetMenu(fileName = "PeekLook_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Peek & Look")]
public class PeekLookBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Angles")]
    [Range(0f, 35f)]
    [Tooltip("Yaw angle in degrees for the curious side glance.")]
    public float yawAngle = 16f;

    [Range(0f, 20f)]
    [Tooltip("Subtle side head-tilt roll in degrees accompanying each glance.")]
    public float rollAngle = 6f;

    [Range(0.2f, 1f)]
    [Tooltip("Ratio applied to the opposite counter-glance.")]
    public float counterRatio = 0.85f;

    [Tooltip("If true, randomly picks left or right for the first glance.")]
    public bool randomizeFirstSide = true;

    [Header("Timing")]
    [Min(0.05f)] public float firstTurnDuration = 0.18f;
    [Min(0f)] public float holdDuration = 0.25f;
    [Min(0.05f)] public float switchTurnDuration = 0.26f;
    [Min(0.05f)] public float returnDuration = 0.18f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float t1 = firstTurnDuration * scale;
        float h1 = holdDuration * scale;
        float t2 = switchTurnDuration * scale;
        float h2 = holdDuration * 0.6f * scale;
        float t3 = returnDuration * scale;

        float sign = randomizeFirstSide && Random.value < 0.5f ? -1f : 1f;
        Quaternion firstRot = rig.restLocalRotation * Quaternion.Euler(0f, yawAngle * sign, -rollAngle * sign);
        Quaternion secondRot = rig.restLocalRotation * Quaternion.Euler(0f, -yawAngle * counterRatio * sign, rollAngle * counterRatio * sign);

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(rig.target.DOLocalRotateQuaternion(firstRot, t1).SetEase(Ease.OutSine));
        if (h1 > 0f) seq.AppendInterval(h1);
        seq.Append(rig.target.DOLocalRotateQuaternion(secondRot, t2).SetEase(Ease.InOutSine));
        if (h2 > 0f) seq.AppendInterval(h2);
        seq.Append(rig.target.DOLocalRotateQuaternion(rig.restLocalRotation, t3).SetEase(Ease.InOutSine));
        BindRestoreOnComplete(seq, rig);

        return context.startDelay + t1 + h1 + t2 + h2 + t3;
    }
}
