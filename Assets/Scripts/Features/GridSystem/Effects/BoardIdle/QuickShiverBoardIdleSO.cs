using DG.Tweening;
using UnityEngine;

/// <summary>
/// High-frequency, micro-amplitude deterministic shiver (0.25s) wrapped in a sin(pi*t) envelope.
/// </summary>
[CreateAssetMenu(fileName = "QuickShiver_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Quick Shiver")]
public class QuickShiverBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Shiver Dynamics")]
    [Min(0.08f)]
    [Tooltip("Total duration of the shiver burst in seconds.")]
    public float duration = 0.25f;

    [Min(1)]
    [Tooltip("Number of full oscillation cycles inside duration.")]
    public int cycles = 4;

    [Tooltip("Peak Euler shiver amplitude in degrees.")]
    public Vector3 rotationAmplitude = new Vector3(1.5f, 4.5f, 3.5f);

    [Tooltip("Peak local positional micro-jitter in world units.")]
    public Vector3 positionAmplitude = new Vector3(0.014f, 0f, 0.014f);

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float safeDuration = duration * Mathf.Max(0.1f, context.durationScale);
        int safeCycles = Mathf.Max(1, cycles);
        BoardIdleCellRig capturedRig = rig;
        Vector3 rotAmp = rotationAmplitude;
        Vector3 posAmp = positionAmplitude;

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(DOTween.To(() => 0f, progress =>
        {
            if (capturedRig.target == null) return;
            float envelope = Mathf.Sin(progress * Mathf.PI);
            float wave = Mathf.Sin(progress * safeCycles * Mathf.PI * 2f) * envelope;
            capturedRig.target.localRotation = capturedRig.restLocalRotation * Quaternion.Euler(rotAmp * wave);
            capturedRig.target.localPosition = capturedRig.restLocalPosition + posAmp * wave;
        }, 1f, safeDuration).SetEase(Ease.Linear));
        BindRestoreOnComplete(seq, capturedRig);

        return context.startDelay + safeDuration;
    }
}
