using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Stateless ScriptableObject base for finite DOTween world decor motions.
    /// Resolves animation pivots, kills stale tweens, restores canonical transforms,
    /// and optionally triggers pooled particle bursts at peak keyframes.
    /// </summary>
    public abstract class WorldDecorMotionSO : ScriptableObject
    {
        public const string AnimationPivotName = "AnimationPivot";

        [Header("Target & Pooled VFX")]
        [Tooltip("When true, resolves a child named AnimationPivot if available on the decor hierarchy.")]
        public bool preferAnimationPivot = true;

        [Tooltip("Optional pooled particle prefab spawned at peak motion keyframe via IPoolService.")]
        public GameObject localBurstVfxPrefab;

        [Tooltip("World-space offset added above the decor pivot when spawning localBurstVfxPrefab.")]
        public Vector3 localBurstOffset = new Vector3(0f, 0.5f, 0f);

        public Transform ResolveTarget(Transform root, Transform explicitPivot)
        {
            if (explicitPivot != null)
            {
                return explicitPivot;
            }

            if (root != null && preferAnimationPivot)
            {
                Transform namedPivot = root.Find(AnimationPivotName);
                if (namedPivot != null)
                {
                    return namedPivot;
                }
            }

            return root;
        }

        public static bool IsLivePoolService(IPoolService poolService)
        {
            if (poolService == null) return false;
            return !(poolService is UnityEngine.Object unityObj) || unityObj != null;
        }

        public static IPoolService ResolveLivePoolService(IPoolService preferred = null)
        {
            if (IsLivePoolService(preferred))
            {
                return preferred;
            }

            if (ServiceLocator.TryGet<IPoolService>(out var located) && IsLivePoolService(located))
            {
                return located;
            }

            return null;
        }

        public void KillAndRestore(in WorldDecorRig rig)
        {
            if (!rig.IsValid || !rig.Target.gameObject.scene.isLoaded) return;

            DOTween.Kill(rig.Target, complete: false);
            rig.Target.DOKill(complete: false);
            RestoreTransform(rig);
        }

        public static void RestoreTransform(in WorldDecorRig rig)
        {
            if (!rig.IsValid || !rig.Target.gameObject.scene.isLoaded) return;

            rig.Target.localPosition = rig.CanonicalLocalPosition;
            rig.Target.localRotation = rig.CanonicalLocalRotation;
            rig.Target.localScale = rig.CanonicalLocalScale;
        }

        protected Sequence BeginRigSequence(in WorldDecorRig rig)
        {
            KillAndRestore(rig);
            Sequence seq = DOTween.Sequence();
            seq.SetTarget(rig.Target);
            seq.SetLink(rig.Target.gameObject, LinkBehaviour.KillOnDisable);
            return seq;
        }

        protected void ScheduleLocalBurstVfx(
            Sequence seq,
            Transform target,
            IPoolService poolService,
            float triggerTimeSeconds)
        {
            if (seq == null || target == null || localBurstVfxPrefab == null)
            {
                return;
            }

            Vector3 burstOffset = localBurstOffset;
            GameObject prefab = localBurstVfxPrefab;
            seq.InsertCallback(Mathf.Max(0f, triggerTimeSeconds), () =>
            {
                if (target == null || !target.gameObject.activeInHierarchy || !target.gameObject.scene.isLoaded)
                {
                    return;
                }

                IPoolService livePool = ResolveLivePoolService(poolService);
                if (livePool != null)
                {
                    livePool.SpawnObject(prefab, target.position + burstOffset, Quaternion.identity, PoolType.ParticleSystem);
                }
            });
        }

        protected static float ResolveDuration(float baseDuration, in WorldMotionContext context)
        {
            float scale = context.DurationScale > 0.05f ? context.DurationScale : 1f;
            return Mathf.Max(0.05f, baseDuration * scale);
        }

        protected static float ResolveIntensity(in WorldMotionContext context)
        {
            return context.Intensity > 0.01f ? context.Intensity : 1f;
        }

        public abstract float Play(
            in WorldDecorRig rig,
            in WorldMotionContext context,
            IPoolService poolService = null);
    }
}
