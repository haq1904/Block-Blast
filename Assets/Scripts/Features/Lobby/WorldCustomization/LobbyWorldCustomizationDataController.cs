using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Content;
using UnityEngine;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    /// <summary>
    /// Active controller managing World Customization presentation and transaction lifecycle in the Lobby.
    /// Injects dependencies, reconciles cloud selections on Lobby activation, coordinates carousel navigation,
    /// and handles server-authoritative Use/UnUse selection transactions with guarded compensation.
    /// </summary>
    public sealed class LobbyWorldCustomizationDataController : MonoBehaviour
    {
        [Tooltip("The static customization catalog containing world definitions.")]
        [SerializeField] private WorldCustomizationCatalogSO _catalog;

        [Tooltip("The passive overlay view displaying customization UI.")]
        [SerializeField] private LobbyWorldCustomizationOverlayView _overlayView;

        private IWorldCustomizationCloudService _cloudService;
        private IWorldService _worldService;
        private WorldCustomizationSelectionApplier _selectionApplier;
        private WorldCustomizationLobbyMapper _mapper;

        private int _currentCarouselIndex;
        private bool _isBusy;
        private WorldCustomizationLobbyPresentationState? _activeBusyState;
        private string _busyErrorMessage;
        private bool _hasSyncedThisSession;
        private bool _isOverlayOpen;
        private CancellationTokenSource _lifecycleCts;

        public WorldCustomizationCatalogSO Catalog
        {
            get => _catalog;
            set => _catalog = value;
        }

        public LobbyWorldCustomizationOverlayView OverlayView
        {
            get => _overlayView;
            set => _overlayView = value;
        }

        public WorldCustomizationSelectionApplier SelectionApplier => _selectionApplier;

        public void Initialize(
            WorldCustomizationCatalogSO catalog,
            LobbyWorldCustomizationOverlayView overlayView,
            IWorldCustomizationCloudService cloudService,
            IWorldService worldService,
            WorldCustomizationSelectionApplier selectionApplier = null)
        {
            _catalog = catalog;
            _overlayView = overlayView;
            _cloudService = cloudService;
            _worldService = worldService;
            _selectionApplier = selectionApplier ?? (worldService != null ? new WorldCustomizationSelectionApplier(worldService) : null);
            _mapper ??= new WorldCustomizationLobbyMapper();

            BindListeners();
        }

        private void Awake()
        {
            _lifecycleCts = new CancellationTokenSource();
            _mapper ??= new WorldCustomizationLobbyMapper();
        }

        private void Start()
        {
            if (_cloudService == null && ServiceLocator.TryGet<IWorldCustomizationCloudService>(out var cs))
            {
                _cloudService = cs;
            }

            if (_worldService == null && ServiceLocator.TryGet<IWorldService>(out var ws))
            {
                _worldService = ws;
            }

            if (_selectionApplier == null && _worldService != null)
            {
                _selectionApplier = new WorldCustomizationSelectionApplier(_worldService);
            }

            BindListeners();

            // Automatic reconciliation on Lobby activation without requiring overlay to open
            ReconcileSelectionOnActivation();

            // Best-effort session sync on Lobby start
            _ = EnsureFreshAsync();
        }

        private void OnDestroy()
        {
            _lifecycleCts?.Cancel();
            _lifecycleCts?.Dispose();
            _lifecycleCts = null;

            UnbindListeners();
            _selectionApplier?.Dispose();
        }

        private void BindListeners()
        {
            if (_cloudService != null)
            {
                _cloudService.StateChanged -= HandleCloudStateChanged;
                _cloudService.StateChanged += HandleCloudStateChanged;
            }

            if (_overlayView != null)
            {
                _overlayView.Opened -= HandleOverlayOpened;
                _overlayView.Opened += HandleOverlayOpened;

                _overlayView.Closed -= HandleOverlayClosed;
                _overlayView.Closed += HandleOverlayClosed;

                _overlayView.CloseRequested -= HandleCloseRequested;
                _overlayView.CloseRequested += HandleCloseRequested;

                _overlayView.PreviousRequested -= HandlePreviousRequested;
                _overlayView.PreviousRequested += HandlePreviousRequested;

                _overlayView.NextRequested -= HandleNextRequested;
                _overlayView.NextRequested += HandleNextRequested;

                _overlayView.UseRequested -= HandleUseRequested;
                _overlayView.UseRequested += HandleUseRequested;

                _overlayView.UnuseRequested -= HandleUnuseRequested;
                _overlayView.UnuseRequested += HandleUnuseRequested;
            }
        }

        private void UnbindListeners()
        {
            if (_cloudService != null)
            {
                _cloudService.StateChanged -= HandleCloudStateChanged;
            }

            if (_overlayView != null)
            {
                _overlayView.Opened -= HandleOverlayOpened;
                _overlayView.Closed -= HandleOverlayClosed;
                _overlayView.CloseRequested -= HandleCloseRequested;
                _overlayView.PreviousRequested -= HandlePreviousRequested;
                _overlayView.NextRequested -= HandleNextRequested;
                _overlayView.UseRequested -= HandleUseRequested;
                _overlayView.UnuseRequested -= HandleUnuseRequested;
            }
        }

        public async void ReconcileSelectionOnActivation()
        {
            if (_cloudService == null || _selectionApplier == null || _catalog == null) return;

            var state = _cloudService.State;
            if (state.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(state.Snapshot.SelectedWorldId))
            {
                string targetId = state.Snapshot.SelectedWorldId;
                if (_catalog.TryGetWorld(targetId, out _))
                {
                    await _selectionApplier.ApplySelectionAsync(targetId);
                }
            }
        }

        public async Task EnsureFreshAsync()
        {
            if (_cloudService == null) return;
            if (_hasSyncedThisSession && !_cloudService.State.NeedsSync) return;

            var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;
            try
            {
                var result = await _cloudService.SyncAsync(ct);
                if (result.IsSuccess)
                {
                    _hasSyncedThisSession = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyWorldCustomizationDataController] EnsureFreshAsync failed: {ex.Message}");
            }
        }

        private void HandleCloudStateChanged(WorldCustomizationCloudState newState)
        {
            if (newState == null) return;

            // Reconcile selection if snapshot is authoritative
            if (newState.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(newState.Snapshot.SelectedWorldId))
            {
                string targetId = newState.Snapshot.SelectedWorldId;
                if (_catalog != null && _catalog.TryGetWorld(targetId, out _) && _selectionApplier != null)
                {
                    _ = _selectionApplier.ApplySelectionAsync(targetId);
                }
            }

            // Follow-up debounced sync if state becomes NeedsSync while overlay is active
            if (_isOverlayOpen && newState.NeedsSync)
            {
                _ = EnsureFreshAsync();
            }

            if (_isOverlayOpen)
            {
                RenderCurrent();
            }
        }

        private void HandleOverlayOpened()
        {
            _isOverlayOpen = true;

            // Set carousel index to currently active/selected world
            SyncIndexToActiveWorld();

            RenderCurrent();

            if (!_hasSyncedThisSession || (_cloudService != null && _cloudService.State.NeedsSync))
            {
                _ = EnsureFreshAsync();
            }
        }

        private void HandleOverlayClosed()
        {
            _isOverlayOpen = false;
        }

        private void HandleCloseRequested()
        {
            if (_isBusy) return;
            _overlayView?.Hide();
        }

        private void HandlePreviousRequested()
        {
            if (_isBusy) return;
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            _currentCarouselIndex = Math.Max(0, _currentCarouselIndex - 1);
            RenderCurrent();
        }

        private void HandleNextRequested()
        {
            if (_isBusy) return;
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            _currentCarouselIndex = Math.Min(_catalog.Worlds.Count - 1, _currentCarouselIndex + 1);
            RenderCurrent();
        }

        private void HandleUseRequested()
        {
            if (_isBusy || _catalog == null || _catalog.Worlds == null) return;
            if (_currentCarouselIndex < 0 || _currentCarouselIndex >= _catalog.Worlds.Count) return;

            var targetDef = _catalog.Worlds[_currentCarouselIndex];
            if (targetDef == null) return;

            _ = ExecuteSelectionTransactionAsync(targetDef.WorldId);
        }

        private void HandleUnuseRequested()
        {
            if (_isBusy || _catalog == null) return;

            // UnUse selects the catalog default world
            string defaultId = !string.IsNullOrEmpty(_catalog.DefaultWorldId) ? _catalog.DefaultWorldId : "default";
            _ = ExecuteSelectionTransactionAsync(defaultId);
        }

        public async Task<bool> ExecuteSelectionTransactionAsync(string targetWorldId)
        {
            if (string.IsNullOrWhiteSpace(targetWorldId) || _cloudService == null || _selectionApplier == null)
            {
                return false;
            }

            var currentState = _cloudService.State;
            if (!currentState.HasAuthoritativeSnapshot)
            {
                return false;
            }

            var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;

            string previousServerWorldId = currentState.Snapshot.SelectedWorldId;
            long expectedRevision = currentState.Snapshot.WorldStateRevision;

            // Preflight target existence in runtime world service
            if (_worldService != null && !_worldService.TryGetWorld(targetWorldId, out _))
            {
                Debug.LogWarning($"[LobbyWorldCustomizationDataController] Target world '{targetWorldId}' not found in IWorldService.");
                return false;
            }

            _isBusy = true;
            _activeBusyState = WorldCustomizationLobbyPresentationState.Selecting;
            _overlayView?.SetCommandLock(true);
            RenderCurrent();

            try
            {
                // Step 1: Execute server selection
                var selectResult = await _cloudService.SelectWorldAsync(targetWorldId, expectedRevision, ct);
                if (!selectResult.IsSuccess)
                {
                    _busyErrorMessage = selectResult.ErrorCode;
                    _activeBusyState = WorldCustomizationLobbyPresentationState.LocalApplyFailed;
                    return false;
                }

                var commandResult = selectResult.Value;
                if (commandResult.Status == WorldSelectionStatus.Conflict)
                {
                    // Server conflict: adopt latest snapshot and return
                    _activeBusyState = null;
                    return false;
                }

                if (commandResult.Status != WorldSelectionStatus.Selected &&
                    commandResult.Status != WorldSelectionStatus.AlreadySelected)
                {
                    _busyErrorMessage = commandResult.ErrorCode;
                    _activeBusyState = WorldCustomizationLobbyPresentationState.LocalApplyFailed;
                    return false;
                }

                // Step 2: Apply locally
                _activeBusyState = WorldCustomizationLobbyPresentationState.ApplyingLocalWorld;
                RenderCurrent();

                bool localSuccess = await _selectionApplier.ApplySelectionAsync(targetWorldId, ct);
                if (!localSuccess)
                {
                    // Step 3: Guarded compensation if local apply failed after server accepted
                    _activeBusyState = WorldCustomizationLobbyPresentationState.LocalApplyFailed;
                    RenderCurrent();

                    long nextExpectedRevision = commandResult.Snapshot != null
                        ? commandResult.Snapshot.WorldStateRevision
                        : expectedRevision + 1;

                    Debug.LogWarning($"[LobbyWorldCustomizationDataController] Local apply failed for '{targetWorldId}'. Initiating guarded compensation to restore '{previousServerWorldId}' at revision {nextExpectedRevision}.");

                    try
                    {
                        await _cloudService.SelectWorldAsync(previousServerWorldId, nextExpectedRevision, ct);
                    }
                    catch (Exception compEx)
                    {
                        Debug.LogError($"[LobbyWorldCustomizationDataController] Compensation call threw: {compEx.Message}");
                    }

                    return false;
                }

                _activeBusyState = null;
                _busyErrorMessage = null;
                return true;
            }
            finally
            {
                _isBusy = false;
                _activeBusyState = null;
                _overlayView?.SetCommandLock(false);
                RenderCurrent();
            }
        }

        public void RenderCurrent()
        {
            if (_overlayView == null || _mapper == null) return;

            string localAppliedId = _worldService != null ? _worldService.SelectedWorldId : null;
            var cloudState = _cloudService != null ? _cloudService.State : null;

            var viewData = _mapper.Map(
                _catalog,
                cloudState,
                localAppliedId,
                _currentCarouselIndex,
                _isBusy,
                _activeBusyState,
                _busyErrorMessage);

            _overlayView.Render(viewData);
        }

        private void SyncIndexToActiveWorld()
        {
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            string activeId = null;
            if (_cloudService != null && _cloudService.State.HasAuthoritativeSnapshot)
            {
                activeId = _cloudService.State.Snapshot.SelectedWorldId;
            }
            if (string.IsNullOrEmpty(activeId) && _worldService != null)
            {
                activeId = _worldService.SelectedWorldId;
            }

            if (!string.IsNullOrEmpty(activeId))
            {
                for (int i = 0; i < _catalog.Worlds.Count; i++)
                {
                    if (_catalog.Worlds[i] != null &&
                        string.Equals(_catalog.Worlds[i].WorldId, activeId, StringComparison.Ordinal))
                    {
                        _currentCarouselIndex = i;
                        return;
                    }
                }
            }

            _currentCarouselIndex = 0;
        }
    }
}
