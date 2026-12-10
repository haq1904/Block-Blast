using DG.Tweening;
using UnityEngine;

/// <summary>
/// Versatile ambient pulse supporting gentle breathing for Pet blocks or subtle creak tilt for Crate blocks.
/// </summary>
[CreateAssetMenu(fileName = "SoftBreath_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Soft Breath or Creak")]
public class SoftBreathBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Breath / Creak Shape")]
    [Tooltip("Peak relative scale multiplier at maximum inhale/creak.")]
    public Vector3 peakScale = new Vector3(1.035f, 1.04f, 1.025f);

    [Tooltip("Optional subtle local tilt angle (e.g., (1.6, 0, 1.8) for wooden crate creaks; zero for pure breath).")]
    public Vector3 creakTiltEuler = Vector3.zero;

    [Tooltip("If true, randomly flips creakTiltEuler sign.")]
    public bool randomizeTiltSign = true;

    [Header("Timing")]
    [Min(0.05f)] public float inhaleDuration = 0.48f;
    [Min(0f)] public float holdDuration = 0.08f;
    [Min(0.05f)] public float exhaleDuration = 0.54f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float tIn = inhaleDuration * scale;
        float tHold = holdDuration * scale;
        float tOut = exhaleDuration * scale;

        Vector3 targetScale = Vector3.Scale(rig.restLocalScale, peakScale);
        bool hasTilt = creakTiltEuler.sqrMagnitude > 0.0001f;
        float tiltSign = randomizeTiltSign && Random.value < 0.5f ? -1f : 1f;
        Quaternion tiltRot = hasTilt
            ? rig.restLocalRotation * Quaternion.Euler(creakTiltEuler * tiltSign)
            : rig.restLocalRotation;

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(rig.target.DOScale(targetScale, tIn).SetEase(Ease.InOutSine));
        if (hasTilt)
        {
            seq.Join(rig.target.DOLocalRotateQuaternion(tiltRot, tIn).SetEase(Ease.InOutSine));
        }

        if (tHold > 0f)
        {
            seq.AppendInterval(tHold);
        }

        seq.Append(rig.target.DOScale(rig.restLocalScale, tOut).SetEase(Ease.InOutSine));
        if (hasTilt)
        {
            seq.Join(rig.target.DOLocalRotateQuaternion(rig.restLocalRotation, tOut).SetEase(Ease.InOutSine));
        }

        BindRestoreOnComplete(seq, rig);
        return context.startDelay + tIn + tHold + tOut;
    }
}
