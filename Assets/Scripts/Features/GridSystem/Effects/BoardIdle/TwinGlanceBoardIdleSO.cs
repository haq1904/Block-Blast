using DG.Tweening;
using UnityEngine;

/// <summary>
/// Paired neighbor interaction: cell A tilts/hops toward adjacent cell B, and cell B replies after a short beat.
/// </summary>
[CreateAssetMenu(fileName = "TwinGlance_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Twin Glance")]
public class TwinGlanceBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Glance & Hop")]
    [Range(0f, 25f)]
    [Tooltip("Surface tilt angle leaning toward the neighboring partner cell.")]
    public float leanAngle = 10f;

    [Range(0f, 25f)]
    [Tooltip("Subtle local yaw added while facing the partner.")]
    public float yawTowardPartner = 8f;

    [Range(0f, 0.15f)]
    [Tooltip("Small vertical hop accompanying the friendly glance.")]
    public float hopLift = 0.045f;

    public Vector3 hopScale = new Vector3(0.97f, 1.05f, 0.97f);

    [Header("Timing")]
    [Min(0f)]
    [Tooltip("Delay in seconds before the second partner cell responds.")]
    public float partnerResponseDelay = 0.12f;

    [Min(0.05f)] public float turnInDuration = 0.16f;
    [Min(0f)] public float holdDuration = 0.22f;
    [Min(0.05f)] public float returnDuration = 0.18f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float tIn = turnInDuration * scale;
        float tHold = holdDuration * scale;
        float tOut = returnDuration * scale;

        Quaternion lookRot = ComputeSurfaceTiltRotation(rig, context.worldTargetDirection, leanAngle, yawTowardPartner);
        Vector3 hopPos = rig.restLocalPosition + Vector3.up * hopLift;
        Vector3 peakScale = Vector3.Scale(rig.restLocalScale, hopScale);

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(rig.target.DOLocalRotateQuaternion(lookRot, tIn).SetEase(Ease.OutSine));
        seq.Join(rig.target.DOLocalMove(hopPos, tIn * 0.65f).SetEase(Ease.OutQuad));
        seq.Join(rig.target.DOScale(peakScale, tIn * 0.65f).SetEase(Ease.OutQuad));

        float settleHopStart = tIn * 0.65f;
        float settleHopDur = Mathf.Max(0.04f, tIn - settleHopStart);
        seq.Insert(context.startDelay + settleHopStart, rig.target.DOLocalMove(rig.restLocalPosition, settleHopDur).SetEase(Ease.InQuad));
        seq.Insert(context.startDelay + settleHopStart, rig.target.DOScale(rig.restLocalScale, settleHopDur).SetEase(Ease.OutSine));

        if (tHold > 0f)
        {
            seq.AppendInterval(tHold);
        }

        seq.Append(rig.target.DOLocalRotateQuaternion(rig.restLocalRotation, tOut).SetEase(Ease.InOutSine));
        BindRestoreOnComplete(seq, rig);

        return context.startDelay + tIn + tHold + tOut;
    }
}
