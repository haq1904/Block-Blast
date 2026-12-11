using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.Lobby;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Persistent manager coordinating world customization, catalog resolution,
    /// transactional content scene swaps, and gameplay signal forwarding to active reactors.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class WorldManager : MonoBehaviour, IWorldService, IWorldContentReadinessService, IWorldGameplaySignalBindingService
    {
        [Tooltip("The static world catalog containing definitions and content scene paths.")]
        [SerializeField] private WorldCatalogSO _catalog;

        private IWorldSelectionStore _selectionStore;
        private IWorldContentSceneLoader _sceneLoader;
        private ISceneService _sceneService;
        private string _selectedWorldId;
        private IWorldContentScene _activeContentRoot;
        private Scene _activeContentScene;
        private WorldContentPresentation _desiredPresentation = WorldContentPresentation.None;
        private bool _isChangingWorld;
        private bool _isRegisteredWithServiceLocator;
        private CancellationTokenSource _destroyCts = new CancellationTokenSource();
        private CancellationTokenSource _contentRequestCts;
        private Task _contentRequestTask;

        // Router for bound gameplay services to active world visual manager
        private WorldGameplayVisualRouter _gameplayVisualRouter;

        public string SelectedWorldId => _selectedWorldId;
        public bool HasPersistedSelection =>
            _selectionStore != null &&
            _selectionStore.HasSavedSelection &&
            _catalog != null &&
            _catalog.TryGetWorld(_selectionStore.GetSelectedWorldId(null), out _);
        public WorldCatalogSO Catalog => _catalog;
        public WorldContentPresentation DesiredPresentation => _desiredPresentation;
        public IWorldContentScene ActiveContent =>
            TryGetLiveActiveContent(out var content) ? content : null;
        public IWorldVisualManager ActiveVisualManager =>
            TryGetLiveActiveContent(out var content) ? content.VisualManager : null;

        public bool IsSelectedContentReady
        {
            get
            {
                if (!TryGetLiveActiveContent(out var liveContent))
                {
                    return false;
                }

                if (!string.Equals(liveContent.WorldId, _selectedWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (liveContent.CurrentPresentation != _desiredPresentation)
                {
                    return false;
                }

                if (_desiredPresentation == WorldContentPresentation.WorldAndLobby)
                {
                    bool visualReady = liveContent.VisualManager != null && liveContent.VisualManager.IsReadyFor(_desiredPresentation);
                    bool fogReady = ServiceLocator.TryGet<BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService>(out var fog) && fog != null && fog.IsReady;
                    return visualReady && fogReady;
                }

                if (_desiredPresentation == WorldContentPresentation.WorldAndPlay)
                {
                    return liveContent.VisualManager != null && liveContent.VisualManager.IsReadyFor(_desiredPresentation);
                }

                return true;
            }
        }

        public event Action<WorldDefinition> SelectedWorldChanged;

        private void Awake()
        {
            if (ServiceLocator.TryGet<IWorldService>(out var existing) && existing != null && !ReferenceEquals(existing, this))
            {
                Debug.LogWarning("[WorldManager] An active IWorldService is already registered. Destroying duplicate.", this);
                Destroy(gameObject);
                return;
            }

            if (_destroyCts == null || _destroyCts.IsCancellationRequested)
            {
                _destroyCts = new CancellationTokenSource();
            }

            DontDestroyOnLoad(gameObject);
            EnsureRouterInitialized();
            Initialize(_catalog, _selectionStore ?? new LocalPrefsWorldSelectionStore(), _sceneLoader ?? new UnityWorldContentSceneLoader(), _sceneService);

            ServiceLocator.Register<IWorldService>(this);
            ServiceLocator.Register<IWorldContentReadinessService>(this);
            ServiceLocator.Register<IWorldGameplaySignalBindingService>(this);
            _isRegisteredWithServiceLocator = true;
        }

        private void Start()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        public void Initialize(
            WorldCatalogSO catalog,
            IWorldSelectionStore selectionStore = null,
            IWorldContentSceneLoader sceneLoader = null,
            ISceneService sceneService = null)
        {
            _catalog = catalog;
            _selectionStore = selectionStore ?? new LocalPrefsWorldSelectionStore();
            _sceneLoader = sceneLoader ?? new UnityWorldContentSceneLoader();
            _sceneService = sceneService;

            if (_catalog != null && !_catalog.ValidateCatalog(out var catalogError))
            {
                Debug.LogError($"[WorldManager] Catalog validation failed: {catalogError}");
            }

            string defaultId = _catalog != null ? _catalog.DefaultWorldId : "default";
            string savedId = _selectionStore.GetSelectedWorldId(defaultId);

            if (_catalog != null && _catalog.TryGetWorld(savedId, out _))
            {
                _selectedWorldId = savedId;
            }
            else
            {
                _selectedWorldId = defaultId;
            }
        }

        public Task PendingContentRequestTask => _contentRequestTask;

        public void SetSceneServiceForTest(ISceneService sceneService)
        {
            _sceneService = sceneService;
        }

        public void SetActiveContentForTest(IWorldContentScene contentScene, Scene scene = default)
        {
            _activeContentRoot = contentScene;
            _activeContentScene = scene;
        }

        public void SetDesiredPresentationForTest(WorldContentPresentation presentation)
        {
            _desiredPresentation = presentation;
        }

        private void OnDestroy()
        {
            UnbindGameplayServices();
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;

            if (_contentRequestCts != null)
            {
                try
                {
                    _contentRequestCts.Cancel();
                    _contentRequestCts.Dispose();
                }
                catch (ObjectDisposedException) { }
                _contentRequestCts = null;
            }

            if (_destroyCts != null)
            {
                try
                {
                    _destroyCts.Cancel();
                    _destroyCts.Dispose();
                }
                catch (ObjectDisposedException) { }
            }

            if (_isRegisteredWithServiceLocator)
            {
                ServiceLocator.Unregister<IWorldService>(this);
                ServiceLocator.Unregister<IWorldContentReadinessService>(this);
                ServiceLocator.Unregister<IWorldGameplaySignalBindingService>(this);
                _isRegisteredWithServiceLocator = false;
            }

            UnbindGameplayServices();
        }

        public bool TryGetSelectedWorld(out WorldDefinition definition)
        {
            return TryGetWorld(_selectedWorldId, out definition);
        }

        public bool TryGetWorld(string worldId, out WorldDefinition definition)
        {
            definition = null;
            if (_catalog == null) return false;
            return _catalog.TryGetWorld(worldId, out definition);
        }

        public async Task<WorldChangeResult> ChangeWorldAsync(string worldId, CancellationToken cancellationToken = default)
        {
            if (_isChangingWorld)
            {
                return WorldChangeResult.Busy();
            }

            if (_catalog == null)
            {
                return WorldChangeResult.Failed("Catalog is not initialized.");
            }

            if (!_catalog.TryGetWorld(worldId, out var targetDefinition))
            {
                return WorldChangeResult.Failed($"Target world '{worldId}' not found in catalog.");
            }

            if (string.IsNullOrWhiteSpace(targetDefinition.ContentScenePath))
            {
                return WorldChangeResult.Failed($"Target world '{worldId}' is missing ContentScenePath.");
            }

            if (string.Equals(_selectedWorldId, worldId, StringComparison.OrdinalIgnoreCase) && TryGetLiveActiveContent(out _))
            {
                return WorldChangeResult.Success();
            }

            if (_contentRequestCts != null)
            {
                try
                {
                    _contentRequestCts.Cancel();
                    _contentRequestCts.Dispose();
                }
                catch (ObjectDisposedException) { }
                _contentRequestCts = null;
            }
            _contentRequestTask = null;

            _isChangingWorld = true;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (ServiceLocator.TryGet<ILoadingScreenService>(out var loadingService) && loadingService != null)
                {
                    await loadingService.RunCoveredOperationAsync(async ct =>
                    {
                        await PerformContentSceneSwapAsync(targetDefinition, ct);
                        CommitSelectedWorld(targetDefinition);
                    }, cancellationToken);
                }
                else
                {
                    await PerformContentSceneSwapAsync(targetDefinition, cancellationToken);
                    CommitSelectedWorld(targetDefinition);
                }

                return WorldChangeResult.Success();
            }
            catch (OperationCanceledException)
            {
                return WorldChangeResult.Cancelled("World change was cancelled.");
            }
            catch (Exception ex)
            {
                return WorldChangeResult.Failed(ex.Message);
            }
            finally
            {
                _isChangingWorld = false;
            }
        }

        private void CommitSelectedWorld(WorldDefinition targetDefinition)
        {
            _selectedWorldId = targetDefinition.Id;
            _selectionStore?.SaveSelectedWorldId(_selectedWorldId);
            SelectedWorldChanged?.Invoke(targetDefinition);
        }

        private bool TryGetLiveActiveContent(out IWorldContentScene content)
        {
            if (_activeContentRoot == null)
            {
                content = null;
                return false;
            }

            if (_activeContentRoot is UnityEngine.Object unityObj && unityObj == null)
            {
                ClearActiveContent();
                content = null;
                return false;
            }

            if (_activeContentScene != default && (!_activeContentScene.IsValid() || !_activeContentScene.isLoaded))
            {
                ClearActiveContent();
                content = null;
                return false;
            }

            content = _activeContentRoot;
            return true;
        }

        // --- Gameplay Presentation Signal Binding & Forwarding ---

        public bool TryBindFromServiceLocator(out string error)
        {
            if (!ServiceLocator.TryGet<IGridService>(out var grid) || grid == null)
            {
                error = "IGridService is not available in ServiceLocator.";
                return false;
            }

            if (!ServiceLocator.TryGet<IScoreService>(out var score) || score == null)
            {
                error = "IScoreService is not available in ServiceLocator.";
                return false;
            }

            if (!ServiceLocator.TryGet<ISpawnService>(out var spawn) || spawn == null)
            {
                error = "ISpawnService is not available in ServiceLocator.";
                return false;
            }

            BindGridService(grid);
            BindScoreService(score);
            BindSpawnService(spawn);
            if (ServiceLocator.TryGet<IThemeRotationService>(out var themeRotation) && themeRotation != null)
            {
                BindThemeRotationService(themeRotation);
            }

            SynchronizeActiveWorldVisuals();

            error = null;
            return true;
        }

        public void TryBindGameplayServicesFromLocator()
        {
            TryBindFromServiceLocator(out _);
        }

        private void EnsureRouterInitialized()
        {
            if (_gameplayVisualRouter == null)
            {
                _gameplayVisualRouter = new WorldGameplayVisualRouter(() => ActiveVisualManager);
            }
        }

        public void BindGridService(IGridService grid)
        {
            EnsureRouterInitialized();
            _gameplayVisualRouter.BindGridService(grid);
        }

        public void BindScoreService(IScoreService score)
        {
            EnsureRouterInitialized();
            _gameplayVisualRouter.BindScoreService(score);
        }

        public void BindSpawnService(ISpawnService spawn)
        {
            EnsureRouterInitialized();
            _gameplayVisualRouter.BindSpawnService(spawn);
        }

        public void BindThemeRotationService(IThemeRotationService themeRotation)
        {
            EnsureRouterInitialized();
            _gameplayVisualRouter.BindThemeRotationService(themeRotation);
        }

        public void UnbindGameplayServices()
        {
            _gameplayVisualRouter?.UnbindAll();
        }

        public void SynchronizeActiveWorldVisuals()
        {
            _gameplayVisualRouter?.SynchronizeScoreSnapshot();
        }
    }
}
