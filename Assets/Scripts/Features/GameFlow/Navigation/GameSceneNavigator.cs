using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.WorldCustomization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.GameFlow.Navigation
{
    /// <summary>
    /// Persistent component implementing IGameSceneNavigator, resolving routes via catalog and forwarding to ISceneService.
    /// </summary>
    public sealed class GameSceneNavigator : MonoBehaviour, IGameSceneNavigator
    {
        [Tooltip("Route catalog mapping GameSceneRoute enums to build indexes.")]
        [SerializeField] private GameSceneRouteCatalogSO _routeCatalog;

        private readonly CancellationTokenSource _destroyCts = new();
        private bool _isRegistered;

        public bool IsTransitioning => ServiceLocator.TryGet<ISceneService>(out var sceneService) && sceneService.IsTransitioning;

        public GameSceneRouteCatalogSO RouteCatalog
        {
            get => _routeCatalog;
            set => _routeCatalog = value;
        }

        private void Awake()
        {
            if (ServiceLocator.TryGet<IGameSceneNavigator>(out var existing) && existing != null && !ReferenceEquals(existing, this))
            {
                Debug.LogWarning("[GameSceneNavigator] An active IGameSceneNavigator is already registered. Destroying duplicate component.", this);
                if (Application.isPlaying)
                {
                    Destroy(this);
                }
                else
                {
                    DestroyImmediate(this);
                }
                return;
            }

            ServiceLocator.Register<IGameSceneNavigator>(this);
            _isRegistered = true;
        }

        public async Task LoadAsync(
            GameSceneRoute route,
            SceneTransitionPresentation presentation,
            float minimumVisibleDuration = 0f)
        {
            if (_routeCatalog == null)
            {
                throw new InvalidOperationException("[GameSceneNavigator] RouteCatalog is not assigned.");
            }

            if (!ServiceLocator.TryGet<ISceneService>(out var sceneService))
            {
                throw new InvalidOperationException("[GameSceneNavigator] ISceneService not found in ServiceLocator.");
            }

            if (route == GameSceneRoute.Intro)
            {
                if (ServiceLocator.TryGet<IWorldGameplaySignalBindingService>(out var introBinding) && introBinding != null)
                {
                    introBinding.UnbindGameplayServices();
                }

                int introIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Intro);
                var request = new SceneLoadRequest(introIndex, LoadSceneMode.Single, minimumVisibleDuration, presentation);
                await sceneService.LoadSceneAsync(request, _destroyCts.Token);
                return;
            }

            int worldIndex = _routeCatalog.WorldBuildIndex;
            int targetIndex = _routeCatalog.GetBuildIndex(route);

            int[] loadIndexes;
            int[] unloadIndexes;

            if (route == GameSceneRoute.Lobby)
            {
                if (ServiceLocator.TryGet<IWorldGameplaySignalBindingService>(out var lobbyBinding) && lobbyBinding != null)
                {
                    lobbyBinding.UnbindGameplayServices();
                }

                int introIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Intro);
                int playIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Play);
                loadIndexes = new[] { worldIndex, targetIndex };
                unloadIndexes = new[] { playIndex, introIndex };
            }
            else if (route == GameSceneRoute.Play)
            {
                int introIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Intro);
                int lobbyIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Lobby);
                loadIndexes = new[] { worldIndex, targetIndex };
                unloadIndexes = new[] { lobbyIndex, introIndex };
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(route), route, "Unsupported GameSceneRoute value.");
            }

            var additiveRequest = new AdditiveSceneTransitionRequest(
                targetSceneBuildIndex: targetIndex,
                loadBuildIndexes: loadIndexes,
                unloadBuildIndexes: unloadIndexes,
                activeSceneBuildIndex: worldIndex,
                minimumVisibleDuration: minimumVisibleDuration,
                presentation: presentation);

            await sceneService.TransitionAdditiveWithRevealGateAsync(
                additiveRequest,
                ct => PrepareRouteBeforeRevealAsync(route, ct),
                _destroyCts.Token);
        }

        public async Task ReloadPlayAsync(
            SceneTransitionPresentation presentation,
            float minimumVisibleDuration = 0f)
        {
            if (_routeCatalog == null)
            {
                throw new InvalidOperationException("[GameSceneNavigator] RouteCatalog is not assigned.");
            }

            if (!ServiceLocator.TryGet<ISceneService>(out var sceneService))
            {
                throw new InvalidOperationException("[GameSceneNavigator] ISceneService not found in ServiceLocator.");
            }

            if (ServiceLocator.TryGet<IWorldGameplaySignalBindingService>(out var bindingService) && bindingService != null)
            {
                bindingService.UnbindGameplayServices();
            }

            int worldIndex = _routeCatalog.WorldBuildIndex;
            int playIndex = _routeCatalog.GetBuildIndex(GameSceneRoute.Play);

            var reloadRequest = new AdditiveSceneReloadRequest(
                targetSceneBuildIndex: playIndex,
                baseActiveSceneBuildIndex: worldIndex,
                minimumVisibleDuration: minimumVisibleDuration,
                presentation: presentation);

            try
            {
                await sceneService.ReloadAdditiveSceneAsync(
                    reloadRequest,
                    ct => PrepareRouteBeforeRevealAsync(GameSceneRoute.Play, ct),
                    _destroyCts.Token);
            }
            catch
            {
                if (ServiceLocator.TryGet<IWorldGameplaySignalBindingService>(out var fallbackBinding) && fallbackBinding != null)
                {
                    fallbackBinding.TryBindFromServiceLocator(out _);
                }
                throw;
            }
        }

        private static WorldContentPresentation ToPresentation(GameSceneRoute route) => route switch
        {
            GameSceneRoute.Lobby => WorldContentPresentation.WorldAndLobby,
            GameSceneRoute.Play => WorldContentPresentation.WorldAndPlay,
            _ => WorldContentPresentation.None
        };

        private async Task PrepareRouteBeforeRevealAsync(
            GameSceneRoute route,
            CancellationToken cancellationToken)
        {
            if (!ServiceLocator.TryGet<IWorldContentReadinessService>(out var readinessService) || readinessService == null)
            {
                throw new InvalidOperationException("[GameSceneNavigator] Required IWorldContentReadinessService not registered.");
            }

            await readinessService.EnsureSelectedContentReadyAsync(
                ToPresentation(route), cancellationToken);

            ServiceLocator.TryGet<BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService>(out var worldFog);

            if (route == GameSceneRoute.Play)
            {
                if (!ServiceLocator.TryGet<BlockBlast.Features.GameFlow.Play.IPlayRouteActivationService>(out var playActivation) || playActivation == null)
                {
                    throw new InvalidOperationException("[GameSceneNavigator] Required IPlayRouteActivationService not registered from PlayScene.");
                }

                playActivation.ActivateGameplaySystems();

                if (!playActivation.IsGameplayActive)
                {
                    throw new InvalidOperationException("[GameSceneNavigator] Play route activation failed; gameplay systems are not active.");
                }

                if (!ServiceLocator.TryGet<IWorldGameplaySignalBindingService>(out var signalBinding) || signalBinding == null)
                {
                    throw new InvalidOperationException("[GameSceneNavigator] Required IWorldGameplaySignalBindingService not registered.");
                }

                if (!signalBinding.TryBindFromServiceLocator(out var bindError))
                {
                    throw new InvalidOperationException($"[GameSceneNavigator] Failed to bind gameplay services to world: {bindError}");
                }

                if (worldFog != null)
                {
                    await worldFog.RevealTableAsync(cancellationToken);
                }
            }
            else
            {
                worldFog?.ResetImmediate();
            }
        }

        private void OnDestroy()
        {
            _destroyCts.Cancel();
            _destroyCts.Dispose();

            if (_isRegistered)
            {
                ServiceLocator.Unregister<IGameSceneNavigator>(this);
                _isRegistered = false;
            }
        }
    }
}
