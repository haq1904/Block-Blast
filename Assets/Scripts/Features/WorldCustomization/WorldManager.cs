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
    public sealed class WorldManager : MonoBehaviour, IWorldService, IWorldContentReadinessService, IWorldGameplaySignalBindingService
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

        // Bound gameplay services for reaction forwarding
        private IGridService _boundGrid;
        private IScoreService _boundScore;
        private ISpawnService _boundSpawn;
        private bool _hasTriggeredGameOverForCurrentRun;

        public string SelectedWorldId => _selectedWorldId;
        public WorldCatalogSO Catalog => _catalog;
        public WorldContentPresentation DesiredPresentation => _desiredPresentation;
        public IWorldContentScene ActiveContent =>
            TryGetLiveActiveContent(out var content) ? content : null;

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
                    bool receiverReady = liveContent.LobbyVisualReceiver != null && liveContent.LobbyVisualReceiver.IsReady;
                    bool fogReady = ServiceLocator.TryGet<BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService>(out var fog) && fog != null && fog.IsReady;
                    return receiverReady && fogReady;
                }

                if (_desiredPresentation == WorldContentPresentation.WorldAndPlay)
                {
                    return liveContent.PlayReactors != null && liveContent.ScorePresentation != null && liveContent.ScorePresentation.IsReady;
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
            Initialize(_catalog, _selectionStore ?? new SessionWorldSelectionStore(), _sceneLoader ?? new UnityWorldContentSceneLoader(), _sceneService);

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
            _selectionStore = selectionStore ?? new SessionWorldSelectionStore();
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
                    }, cancellationToken);
                }
                else
                {
                    await PerformContentSceneSwapAsync(targetDefinition, cancellationToken);
                }

                _selectedWorldId = targetDefinition.Id;
                _selectionStore?.SaveSelectedWorldId(_selectedWorldId);
                SelectedWorldChanged?.Invoke(targetDefinition);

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

        private async Task PerformContentSceneSwapAsync(WorldDefinition targetDefinition, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (_sceneLoader == null)
            {
                throw new InvalidOperationException("Scene loader is null.");
            }

            Scene newScene = await _sceneLoader.LoadAdditiveAsync(targetDefinition.ContentScenePath, ct);
            ct.ThrowIfCancellationRequested();

            WorldContentSceneRoot candidateRoot = null;
            if (newScene.IsValid() && newScene.isLoaded)
            {
                var roots = newScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    var root = roots[i].GetComponent<WorldContentSceneRoot>();
                    if (root != null)
                    {
                        candidateRoot = root;
                        break;
                    }
                }
            }

            if (candidateRoot == null)
            {
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }
                throw new InvalidOperationException($"Content scene '{targetDefinition.ContentScenePath}' contains no WorldContentSceneRoot component on any root object.");
            }

            if (!string.Equals(candidateRoot.WorldId, targetDefinition.Id, StringComparison.OrdinalIgnoreCase))
            {
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }
                throw new InvalidOperationException($"Content scene root WorldId '{candidateRoot.WorldId}' does not match target definition ID '{targetDefinition.Id}'.");
            }

            Scene oldScene = _activeContentScene;
            IWorldContentScene oldRoot = _activeContentRoot;
            var targetPresentation = _desiredPresentation;

            // Deactivate old presentation first so old receiver unregisters cleanly
            if (oldRoot != null && oldRoot is UnityEngine.Object oldObj && oldObj != null)
            {
                oldRoot.TrySetPresentation(WorldContentPresentation.None, out _);
            }

            // Activate candidate with presentation according to active base scene
            if (!candidateRoot.TrySetPresentation(targetPresentation, out var presError))
            {
                candidateRoot.SetPresentation(WorldContentPresentation.None);
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }

                if (oldRoot != null && oldRoot is UnityEngine.Object oldRootObj && oldRootObj != null)
                {
                    oldRoot.TrySetPresentation(targetPresentation, out _);
                }

                throw new InvalidOperationException($"Failed to configure presentation for candidate world content root: {presError}");
            }

            _activeContentScene = newScene;
            _activeContentRoot = candidateRoot;

            if (targetPresentation == WorldContentPresentation.WorldAndPlay)
            {
                SynchronizeActiveScorePresentation();
            }

            if (oldScene.IsValid() && oldScene.isLoaded && oldScene != newScene)
            {
                try
                {
                    await _sceneLoader.UnloadAsync(oldScene, ct);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WorldManager] Failed to unload old content scene '{oldScene.name}': {ex.Message}");
                }
            }
        }

        public Task EnsureSelectedContentReadyAsync(
            WorldContentPresentation presentation,
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }

            _desiredPresentation = presentation;

            if (TryGetLiveActiveContent(out var liveContent) && string.Equals(liveContent.WorldId, _selectedWorldId, StringComparison.OrdinalIgnoreCase))
            {
                if (liveContent.CurrentPresentation != presentation)
                {
                    if (!liveContent.TrySetPresentation(presentation, out var error))
                    {
                        throw new InvalidOperationException($"Failed to apply presentation '{presentation}' to active content root: {error}");
                    }
                }

                if (presentation == WorldContentPresentation.WorldAndPlay)
                {
                    SynchronizeActiveScorePresentation();
                }

                if (IsSelectedContentReady)
                {
                    return Task.CompletedTask;
                }
            }

            if (IsSelectedContentReady)
            {
                return Task.CompletedTask;
            }

            if (_contentRequestTask != null && !_contentRequestTask.IsCompleted)
            {
                return _contentRequestTask;
            }

            _contentRequestCts?.Cancel();
            _contentRequestCts?.Dispose();
            _contentRequestCts = CancellationTokenSource.CreateLinkedTokenSource(_destroyCts.Token, cancellationToken);
            var token = _contentRequestCts.Token;

            var task = ExecuteEnsureSelectedContentReadyAsync(presentation, token);
            _contentRequestTask = task;
            return task;
        }

        private async Task ExecuteEnsureSelectedContentReadyAsync(
            WorldContentPresentation targetPresentation,
            CancellationToken token)
        {
            await Task.Yield();

            try
            {
                token.ThrowIfCancellationRequested();

                if (this == null) return;
                if (_isChangingWorld) return;

                if (!TryGetSelectedWorld(out var definition))
                {
                    if (_catalog != null && !string.IsNullOrEmpty(_catalog.DefaultWorldId))
                    {
                        _catalog.TryGetWorld(_catalog.DefaultWorldId, out definition);
                        if (definition != null)
                        {
                            _selectedWorldId = definition.Id;
                            _selectionStore?.SaveSelectedWorldId(_selectedWorldId);
                        }
                    }

                    if (definition == null)
                    {
                        throw new InvalidOperationException($"Cannot ensure world readiness: no valid world definition found for ID '{_selectedWorldId}'.");
                    }
                }

                // Check if already loaded
                var scene = SceneManager.GetSceneByPath(definition.ContentScenePath);
                if (!scene.IsValid())
                {
                    string sceneName = System.IO.Path.GetFileNameWithoutExtension(definition.ContentScenePath);
                    scene = SceneManager.GetSceneByName(sceneName);
                }

                if (scene.IsValid() && scene.isLoaded)
                {
                    var roots = scene.GetRootGameObjects();
                    WorldContentSceneRoot foundRoot = null;
                    for (int i = 0; i < roots.Length; i++)
                    {
                        var root = roots[i].GetComponent<WorldContentSceneRoot>();
                        if (root != null)
                        {
                            foundRoot = root;
                            break;
                        }
                    }

                    if (foundRoot != null && string.Equals(foundRoot.WorldId, definition.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeContentScene = scene;
                        _activeContentRoot = foundRoot;
                        if (!foundRoot.TrySetPresentation(targetPresentation, out var error))
                        {
                            throw new InvalidOperationException($"Failed to apply presentation '{targetPresentation}' to adopted content root: {error}");
                        }
                        if (targetPresentation == WorldContentPresentation.WorldAndPlay)
                        {
                            SynchronizeActiveScorePresentation();
                        }
                        return;
                    }
                }

                _isChangingWorld = true;
                try
                {
                    await PerformContentSceneSwapAsync(definition, token);
                }
                finally
                {
                    _isChangingWorld = false;
                }

                if (!IsSelectedContentReady)
                {
                    throw new InvalidOperationException($"World content for '{definition.Id}' was loaded but failed readiness check for presentation '{targetPresentation}'.");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WorldManager] Failed to ensure selected world content readiness: {ex.Message}");
                throw;
            }
            finally
            {
                _contentRequestTask = null;
            }
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            ClearActiveContentIfMatches(unloadedScene);
        }

        public void HandleSceneUnloadedForTest(Scene unloadedScene)
        {
            HandleSceneUnloaded(unloadedScene);
        }

        private void ClearActiveContentIfMatches(Scene unloadedScene)
        {
            if (unloadedScene.handle == default)
            {
                return;
            }

            if (_activeContentScene.handle != default && _activeContentScene == unloadedScene)
            {
                ClearActiveContent();
                if (_desiredPresentation != WorldContentPresentation.None && _destroyCts != null && !_destroyCts.IsCancellationRequested)
                {
                    _ = EnsureSelectedContentReadyAsync(_desiredPresentation, _destroyCts.Token);
                }
            }
        }

        private void ClearActiveContent()
        {
            _activeContentRoot = null;
            _activeContentScene = default;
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

            SynchronizeActiveScorePresentation();

            error = null;
            return true;
        }

        public void TryBindGameplayServicesFromLocator()
        {
            TryBindFromServiceLocator(out _);
        }

        public void BindGridService(IGridService grid)
        {
            if (ReferenceEquals(_boundGrid, grid)) return;
            UnbindGridService();

            _boundGrid = grid;
            if (_boundGrid != null)
            {
                _boundGrid.OnLinesCleared += HandleLinesCleared;
                _boundGrid.OnPlacementResolved += HandlePlacementResolved;
                _boundGrid.OnStressStateChanged += HandleStressStateChanged;
            }
        }

        public void BindScoreService(IScoreService score)
        {
            if (ReferenceEquals(_boundScore, score)) return;
            UnbindScoreService();

            _boundScore = score;
            if (_boundScore != null)
            {
                _boundScore.OnScoreChanged += HandleScoreChanged;
                _boundScore.OnComboChanged += HandleComboChanged;
                SynchronizeActiveScorePresentation();
            }
        }

        public void BindSpawnService(ISpawnService spawn)
        {
            if (ReferenceEquals(_boundSpawn, spawn)) return;
            UnbindSpawnService();

            _boundSpawn = spawn;
            if (_boundSpawn != null)
            {
                _hasTriggeredGameOverForCurrentRun = false;
                _boundSpawn.OnNoMovesLeft += HandleGameOver;
                _boundSpawn.OnBatchSpawned += HandleBatchSpawned;
            }
        }

        public void UnbindGameplayServices()
        {
            UnbindGridService();
            UnbindScoreService();
            UnbindSpawnService();
        }

        private void UnbindGridService()
        {
            if (_boundGrid != null)
            {
                _boundGrid.OnLinesCleared -= HandleLinesCleared;
                _boundGrid.OnPlacementResolved -= HandlePlacementResolved;
                _boundGrid.OnStressStateChanged -= HandleStressStateChanged;
                _boundGrid = null;
            }
        }

        private void UnbindScoreService()
        {
            if (_boundScore != null)
            {
                _boundScore.OnScoreChanged -= HandleScoreChanged;
                _boundScore.OnComboChanged -= HandleComboChanged;
                _boundScore = null;
            }
        }

        private void UnbindSpawnService()
        {
            if (_boundSpawn != null)
            {
                _boundSpawn.OnNoMovesLeft -= HandleGameOver;
                _boundSpawn.OnBatchSpawned -= HandleBatchSpawned;
                _boundSpawn = null;
            }
        }

        private void HandleScoreChanged(int currentScore, int gainedPoints)
        {
            if (TryGetLiveActiveContent(out var content) && content.ScorePresentation != null)
            {
                content.ScorePresentation.PlayScoreChanged(currentScore, gainedPoints);
            }
        }

        public void SynchronizeActiveScorePresentation()
        {
            if (_boundScore != null && TryGetLiveActiveContent(out var content) && content.ScorePresentation != null)
            {
                content.ScorePresentation.SetRunStartSnapshot(_boundScore.CurrentScore, _boundScore.RunStartHighScore);
            }
        }

        private void HandleLinesCleared(List<int> rows, List<int> cols, List<Vector3> comboPositions)
        {
            int total = (rows != null ? rows.Count : 0) + (cols != null ? cols.Count : 0);
            var context = new WorldLineClearContext(total, rows, cols, comboPositions);
            ForEachActiveReactor(r => r.PlayLineClear(context));
        }

        private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
        {
            if (isAllClear)
            {
                var context = new WorldTableClearContext(tilesPlaced, totalLinesCleared);
                ForEachActiveReactor(r => r.PlayTableClear(context));
            }
        }

        private void HandleComboChanged(int combo)
        {
            var context = new WorldComboContext(combo);
            ForEachActiveReactor(r => r.PlayComboChanged(context));
        }

        private void HandleStressStateChanged(bool inStress)
        {
            float ratio = _boundGrid?.OccupancyRatio ?? 0f;
            var context = new WorldStressContext(inStress, ratio);
            ForEachActiveReactor(r => r.PlayStressStateChanged(context));
        }

        private void HandleBatchSpawned(BlockModel[] blocks, Vector3[] positions)
        {
            _hasTriggeredGameOverForCurrentRun = false;
        }

        private void HandleGameOver()
        {
            if (_hasTriggeredGameOverForCurrentRun) return;
            _hasTriggeredGameOverForCurrentRun = true;
            ForEachActiveReactor(r => r.PlayGameOver());
        }

        private void ForEachActiveReactor(Action<IWorldGameplayReactor> action)
        {
            if (action == null || !TryGetLiveActiveContent(out var content)) return;
            var reactors = content.PlayReactors;
            if (reactors != null)
            {
                for (int i = 0; i < reactors.Count; i++)
                {
                    var reactor = reactors[i];
                    if (reactor != null)
                    {
                        action(reactor);
                    }
                }
            }
        }
    }
}
