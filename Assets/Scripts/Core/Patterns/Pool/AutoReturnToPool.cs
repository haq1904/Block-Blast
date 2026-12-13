using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public class AutoReturnToPool : MonoBehaviour
{
    [Tooltip("Pool category used when returning this GameObject to the pool.")]
    [SerializeField] private PoolType poolType = PoolType.ParticleSystem;

    [Tooltip("Fallback lifetime in seconds before returning to pool if no particle system or stop callback fires.")]
    [SerializeField] private float fallbackLifetime = 2.0f;

    private Tween delayTween;
    private IPoolService poolService;

    private void Awake()
    {
        var ps = GetComponent<ParticleSystem>();
        if (ps != null)
        {
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.Callback;
        }
    }

    private void OnEnable()
    {
        TryGetLivePoolService(ref poolService);

        delayTween?.Kill();
        if (fallbackLifetime > 0f)
        {
            delayTween = DOVirtual.DelayedCall(fallbackLifetime, ReturnToPool)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }
    }

    private void OnDisable()
    {
        delayTween?.Kill();
        delayTween = null;
    }

    private void OnParticleSystemStopped()
    {
        ReturnToPool();
    }

    public void ReturnToPool()
    {
        delayTween?.Kill();
        delayTween = null;

        if (gameObject.activeSelf)
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;

            if (TryGetLivePoolService(ref poolService))
            {
                poolService.ReturnObjectToPool(gameObject, poolType);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }

    private static bool TryGetLivePoolService(ref IPoolService cached)
    {
        if (cached is Object cachedUnityObj && cachedUnityObj == null)
        {
            cached = null;
        }

        if (cached != null)
        {
            return true;
        }

        if (ServiceLocator.TryGet<IPoolService>(out var located) &&
            located != null &&
            (!(located is Object locatedUnityObj) || locatedUnityObj != null))
        {
            cached = located;
            return true;
        }

        return false;
    }
}
