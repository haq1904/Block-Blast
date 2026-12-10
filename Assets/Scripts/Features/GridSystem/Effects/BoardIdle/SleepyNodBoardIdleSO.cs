using DG.Tweening;
using UnityEngine;

/// <summary>
/// Long-inactivity sleepy nod: slow drowsy droop followed by a snappy startled wake-up back to rest pose.
/// </summary>
[CreateAssetMenu(fileName = "SleepyNod_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Sleepy Nod")]
public class SleepyNodBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Drowsy Phase")]
    [Tooltip("Slow tilt forward/sideways as the block nods off.")]
    public Vector3 droopEuler = new Vector3(12f, 0f, 2.5f);

    public Vector3 droopScale = new Vector3(1.03f, 0.94f, 1.02f);

    [Min(0.1f)] public float droopDuration = 1.20f;
    [Min(0f)] public float drowsyHoldDuration = 0.15f;

    [Header("Startled Wake Phase")]
    [Tooltip("Brief startled overshoot rotation when waking up.")]
    public Vector3 startleEuler = new Vector3(-3.5f, 0f, 0f);

    public Vector3 startleScale = new Vector3(0.96f, 1.06f, 0.96f);
    [Min(0f)] public float startleLift = 0.03f;

    [Min(0.05f)] public float startleDuration = 0.12f;
    [Min(0.05f)] public float settleDuration = 0.15f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float tDroop = droopDuration * scale;
        float tHold = drowsyHoldDuration * scale;
        float tWake = startleDuration * scale;
        float tSettle = settleDuration * scale;

        Quaternion droopRot = rig.restLocalRotation * Quaternion.Euler(droopEuler);
        Quaternion wakeRot = rig.restLocalRotation * Quaternion.Euler(startleEuler);
        Vector3 wakePos = rig.restLocalPosition + Vector3.up * startleLift;

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(rig.target.DOLocalRotateQuaternion(droopRot, tDroop).SetEase(Ease.InOutSine));
        seq.Join(rig.target.DOScale(Vector3.Scale(rig.restLocalScale, droopScale), tDroop).SetEase(Ease.InOutSine));

        if (tHold > 0f)
        {
            seq.AppendInterval(tHold);
        }

        seq.Append(rig.target.DOLocalRotateQuaternion(wakeRot, tWake).SetEase(Ease.OutBack));
        seq.Join(rig.target.DOScale(Vector3.Scale(rig.restLocalScale, startleScale), tWake).SetEase(Ease.OutBack));
        seq.Join(rig.target.DOLocalMove(wakePos, tWake).SetEase(Ease.OutQuad));

        seq.Append(rig.target.DOLocalRotateQuaternion(rig.restLocalRotation, tSettle).SetEase(Ease.OutSine));
        seq.Join(rig.target.DOScale(rig.restLocalScale, tSettle).SetEase(Ease.OutSine));
        seq.Join(rig.target.DOLocalMove(rig.restLocalPosition, tSettle).SetEase(Ease.OutSine));

        BindRestoreOnComplete(seq, rig);
        return context.startDelay + tDroop + tHold + tWake + tSettle;
    }
}
