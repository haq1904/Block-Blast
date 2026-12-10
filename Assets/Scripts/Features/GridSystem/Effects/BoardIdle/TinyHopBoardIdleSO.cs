using DG.Tweening;
using UnityEngine;

/// <summary>
/// Eager tiny hop micro-fidget: brief squash anticipation -> low vertical hop -> soft landing squash -> settle.
/// </summary>
[CreateAssetMenu(fileName = "TinyHop_BoardIdle", menuName = "Block Blast/Effects/Grid/Board Idle/Tiny Hop")]
public class TinyHopBoardIdleSO : BoardIdleAnimationSO
{
    [Header("Motion")]
    [Range(0.02f, 0.30f)]
    [Tooltip("Peak local Y lift during the hop.")]
    public float hopHeight = 0.10f;

    public Vector3 anticipationScale = new Vector3(1.07f, 0.88f, 1.07f);
    public Vector3 stretchScale = new Vector3(0.94f, 1.08f, 0.94f);
    public Vector3 landingScale = new Vector3(1.05f, 0.92f, 1.05f);

    [Header("Timing")]
    [Min(0.03f)] public float squashDuration = 0.09f;
    [Min(0.03f)] public float riseDuration = 0.13f;
    [Min(0.03f)] public float fallDuration = 0.13f;
    [Min(0.03f)] public float settleDuration = 0.14f;

    public override float Play(in BoardIdleCellRig rig, in BoardIdleContext context)
    {
        if (!rig.IsValid) return 0f;

        float scale = Mathf.Max(0.1f, context.durationScale);
        float tSquash = squashDuration * scale;
        float tRise = riseDuration * scale;
        float tFall = fallDuration * scale;
        float tSettle = settleDuration * scale;

        Vector3 apexPos = rig.restLocalPosition + Vector3.up * hopHeight;

        Sequence seq = BeginRigSequence(rig, context);
        seq.Append(rig.target.DOScale(Vector3.Scale(rig.restLocalScale, anticipationScale), tSquash).SetEase(Ease.OutQuad));
        seq.Append(rig.target.DOLocalMove(apexPos, tRise).SetEase(Ease.OutQuad));
        seq.Join(rig.target.DOScale(Vector3.Scale(rig.restLocalScale, stretchScale), tRise).SetEase(Ease.OutQuad));
        seq.Append(rig.target.DOLocalMove(rig.restLocalPosition, tFall).SetEase(Ease.InQuad));
        seq.Join(rig.target.DOScale(Vector3.Scale(rig.restLocalScale, landingScale), tFall).SetEase(Ease.InQuad));
        seq.Append(rig.target.DOScale(rig.restLocalScale, tSettle).SetEase(Ease.OutSine));
        BindRestoreOnComplete(seq, rig);

        return context.startDelay + tSquash + tRise + tFall + tSettle;
    }
}
