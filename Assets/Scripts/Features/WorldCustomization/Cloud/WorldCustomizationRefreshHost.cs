using BlockBlast.Core;
using BlockBlast.Features.PlayerSession;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    /// <summary>
    /// Persistent host managing the lifecycle of WorldCustomizationRefreshCoordinator.
    /// Runs at execution order -85, ensuring it attaches to IGameResultSubmissionService (-90)
    /// before initial pending game results are flushed.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    [DisallowMultipleComponent]
    public sealed class WorldCustomizationRefreshHost : MonoBehaviour
    {
        private WorldCustomizationRefreshCoordinator _coordinator;

        public WorldCustomizationRefreshCoordinator Coordinator => _coordinator;

        private void Start()
        {
            if (!ServiceLocator.TryGet<IGameResultSubmissionService>(out var submissionService))
            {
                Debug.LogError("[WorldCustomizationRefreshHost] IGameResultSubmissionService not found in ServiceLocator.", this);
                return;
            }

            if (!ServiceLocator.TryGet<IWorldCustomizationCloudService>(out var worldService))
            {
                Debug.LogError("[WorldCustomizationRefreshHost] IWorldCustomizationCloudService not found in ServiceLocator.", this);
                return;
            }

            _coordinator = new WorldCustomizationRefreshCoordinator(submissionService, worldService);
            _coordinator.Start();
        }

        private void OnDestroy()
        {
            _coordinator?.Dispose();
            _coordinator = null;
        }
    }
}
