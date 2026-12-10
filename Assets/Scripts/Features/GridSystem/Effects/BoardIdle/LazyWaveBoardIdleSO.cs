using DG.Tweening;
using UnityEngine;

/// <summary>
/// Subtle board-wide diagonal wave (Mexican wave) sweeping from (0,0) toward (7,7) during inactivity.
/// </summary>
[CreateAssetMenu(fileName = "LazyWave_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Lazy Mexican Wave")]
public class LazyWaveBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Diagonal Wave")]
    [Min(0f)]
    [Tooltip("Stagger delay multiplier per (col + row) diagonal index (~0.038s finishes across 8x8 in ~0.9s).")]
    public float diagonalStepDelay = 0.038f;

    [Range(0.01f, 0.15f)]
    [Tooltip("Subtle upward lift at wave crest.")]
    public float liftHeight = 0.04f;

    [Tooltip("Relative scale pulse at wave crest.")]
    public Vector3 waveScale = new Vector3(1.03f, 1.03f, 1.03f);

    [Header("Timing")]
    [Min(0.04f)] public float riseDuration = 0.17f;
    [Min(0.04f)] public float fallDuration = 0.19f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float tRise = riseDuration * scale;
        float tFall = fallDuration * scale;
        float diagDelay = Mathf.Max(0, rig.gridPos.x + rig.gridPos.y) * diagonalStepDelay;

        Vector3 crestPos = rig.restLocalPosition + Vector3.up * liftHeight;
        Vector3 crestScale = Vector3.Scale(rig.restLocalScale, waveScale);

        Sequence seq = BeginRigSequence(rig, context, diagDelay);
        seq.Append(rig.target.DOLocalMove(crestPos, tRise).SetEase(Ease.InOutSine));
        seq.Join(rig.target.DOScale(crestScale, tRise).SetEase(Ease.InOutSine));
        seq.Append(rig.target.DOLocalMove(rig.restLocalPosition, tFall).SetEase(Ease.InOutSine));
        seq.Join(rig.target.DOScale(rig.restLocalScale, tFall).SetEase(Ease.InOutSine));
        BindRestoreOnComplete(seq, rig);

        return context.startDelay + diagDelay + tRise + tFall;
    }
}
