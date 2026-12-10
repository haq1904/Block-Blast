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
        [SerializeField] private WorldCatalogSO _catalog;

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
        private string _pendingConfirmationWorldId;
        private CancellationTokenSource _lifecycleCts;

        public bool IsConfirmationPending => !string.IsNullOrEmpty(_pendingConfirmationWorldId);

        public WorldCatalogSO Catalog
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
            WorldCatalogSO catalog,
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

            if (_worldService != null)
            {
                _worldService.SelectedWorldChanged -= HandleWorldServiceSelectedWorldChanged;
                _worldService.SelectedWorldChanged += HandleWorldServiceSelectedWorldChanged;
            }

            if (_overlayView != null)
            {
                _overlayView.Opened -= HandleOverlayOpened;
                _overlayView.Opened += HandleOverlayOpened;

                _overlayView.Closed -= HandleOverlayClosed;
                _overlayView.Closed += HandleOverlayClosed;

                _overlayView.PreviousRequested -= HandlePreviousRequested;
                _overlayView.PreviousRequested += HandlePreviousRequested;

                _overlayView.NextRequested -= HandleNextRequested;
                _overlayView.NextRequested += HandleNextRequested;

                _overlayView.UseRequested -= HandleUseRequested;
                _overlayView.UseRequested += HandleUseRequested;

                _overlayView.ConfirmAccepted -= HandleConfirmAccepted;
                _overlayView.ConfirmAccepted += HandleConfirmAccepted;

                _overlayView.ConfirmCancelled -= HandleConfirmCancelled;
                _overlayView.ConfirmCancelled += HandleConfirmCancelled;
            }
        }

        private void UnbindListeners()
        {
            if (_cloudService != null)
            {
                _cloudService.StateChanged -= HandleCloudStateChanged;
            }

            if (_worldService != null)
            {
                _worldService.SelectedWorldChanged -= HandleWorldServiceSelectedWorldChanged;
            }

            if (_overlayView != null)
            {
                _overlayView.Opened -= HandleOverlayOpened;
                _overlayView.Closed -= HandleOverlayClosed;
                _overlayView.PreviousRequested -= HandlePreviousRequested;
                _overlayView.NextRequested -= HandleNextRequested;
                _overlayView.UseRequested -= HandleUseRequested;
                _overlayView.ConfirmAccepted -= HandleConfirmAccepted;
                _overlayView.ConfirmCancelled -= HandleConfirmCancelled;
            }
        }

        private bool IsUndeployedZeroRequirementWorld(string worldId, WorldCustomizationCloudState cloudState)
        {
            if (string.IsNullOrWhiteSpace(worldId) || _catalog == null || !_catalog.TryGetWorld(worldId, out var def) || def == null)
            {
                return false;
            }

            bool isDefault = string.Equals(_catalog.DefaultWorldId, def.Id, StringComparison.Ordinal) ||
                             string.Equals(def.Id, "default", StringComparison.Ordinal);
            bool hasReqs = def.Requirements != null && def.Requirements.Count > 0;
            if (!isDefault && hasReqs)
            {
                return false;
            }

            if (cloudState == null || !cloudState.HasAuthoritativeSnapshot || cloudState.Snapshot == null)
            {
                return true;
            }

            return !cloudState.Snapshot.TryGetWorld(worldId, out _);
        }

        private bool ShouldPreserveLocalSelection(string worldId, WorldCustomizationCloudState cloudState)
        {
            if (string.IsNullOrWhiteSpace(worldId) || _catalog == null || !_catalog.TryGetWorld(worldId, out var def) || def == null)
            {
                return false;
            }

            bool isDefault = string.Equals(_catalog.DefaultWorldId, def.Id, StringComparison.Ordinal) ||
                             string.Equals(def.Id, "default", StringComparison.Ordinal);

            if (!isDefault && IsUndeployedZeroRequirementWorld(worldId, cloudState))
            {
                return true;
            }

            if (_worldService == null || !_worldService.HasPersistedSelection)
            {
                return false;
            }

            bool hasReqs = def.Requirements != null && def.Requirements.Count > 0;
            if (isDefault || !hasReqs)
            {
                return true;
            }

            return cloudState != null &&
                   cloudState.HasAuthoritativeSnapshot &&
                   cloudState.Snapshot != null &&
                   cloudState.Snapshot.TryGetWorld(worldId, out var item) &&
                   item != null &&
                   item.IsUnlocked;
        }

        public void ReconcileSelectionOnActivation()
        {
            if (_cloudService == null || _selectionApplier == null || _catalog == null) return;

            var state = _cloudService.State;
            string currentLocalId = _worldService != null ? _worldService.SelectedWorldId : null;
            if (ShouldPreserveLocalSelection(currentLocalId, state))
            {
                return;
            }

            if (state.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(state.Snapshot.SelectedWorldId))
            {
                string targetId = state.Snapshot.SelectedWorldId;
                if (_catalog.TryGetWorld(targetId, out _))
                {
                    var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;
                    _ = ApplyReconciledSelectionAsync(targetId, ct);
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

            string currentLocalId = _worldService != null ? _worldService.SelectedWorldId : null;
            bool keepLocalSelection = ShouldPreserveLocalSelection(currentLocalId, newState);

            // Reconcile selection if snapshot is authoritative and not mid-transaction or holding a local-authoritative world
            if (!_isBusy && !keepLocalSelection && newState.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(newState.Snapshot.SelectedWorldId))
            {
                string targetId = newState.Snapshot.SelectedWorldId;
                if (_catalog != null && _catalog.TryGetWorld(targetId, out _) && _selectionApplier != null)
                {
                    var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;
                    _ = ApplyReconciledSelectionAsync(targetId, ct);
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

        private async Task ApplyReconciledSelectionAsync(string targetWorldId, CancellationToken ct)
        {
            try
            {
                bool applied = await _selectionApplier.ApplySelectionAsync(targetWorldId, ct);
                if (applied && !ct.IsCancellationRequested && _isOverlayOpen)
                {
                    RenderCurrent();
                }
            }
            catch (OperationCanceledException)
            {
                // Lifecycle cancelled during scene unload.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyWorldCustomizationDataController] Background world reconciliation failed: {ex.Message}");
            }
        }

        private void HandleOverlayOpened()
        {
            _isOverlayOpen = true;
            _pendingConfirmationWorldId = null;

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
            _pendingConfirmationWorldId = null;
        }

        private void HandleWorldServiceSelectedWorldChanged(WorldDefinition _)
        {
            // Close immediately while the loading curtain covers the screen, before HideAsync reveals the Lobby.
            if (_isBusy && _isOverlayOpen)
            {
                _overlayView?.ForceCloseImmediate();
            }
        }

        private void HandlePreviousRequested()
        {
            if (_isBusy || IsConfirmationPending) return;
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            _currentCarouselIndex = Math.Max(0, _currentCarouselIndex - 1);
            RenderCurrent();
        }

        private void HandleNextRequested()
        {
            if (_isBusy || IsConfirmationPending) return;
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            _currentCarouselIndex = Math.Min(_catalog.Worlds.Count - 1, _currentCarouselIndex + 1);
            RenderCurrent();
        }

        private void HandleUseRequested()
        {
            if (_isBusy || IsConfirmationPending || _catalog == null || _catalog.Worlds == null) return;
            if (_currentCarouselIndex < 0 || _currentCarouselIndex >= _catalog.Worlds.Count) return;

            var targetDef = _catalog.Worlds[_currentCarouselIndex];
            if (targetDef == null) return;

            string activeWorldId = GetEffectiveSelectedWorldId();
            if (string.Equals(targetDef.Id, activeWorldId, StringComparison.Ordinal))
            {
                RenderCurrent();
                return;
            }

            _pendingConfirmationWorldId = targetDef.Id;
            _overlayView?.ShowConfirmation(targetDef.DisplayName);
        }

        private void HandleConfirmAccepted()
        {
            if (_isBusy || string.IsNullOrEmpty(_pendingConfirmationWorldId)) return;

            string targetWorldId = _pendingConfirmationWorldId;
            _pendingConfirmationWorldId = null;
            _ = ExecuteSelectionTransactionAsync(targetWorldId);
        }

        private void HandleConfirmCancelled()
        {
            _pendingConfirmationWorldId = null;
            if (_isOverlayOpen)
            {
                RenderCurrent();
            }
        }

        public async Task<bool> ExecuteSelectionTransactionAsync(string targetWorldId)
        {
            if (_isBusy || string.IsNullOrWhiteSpace(targetWorldId) || _selectionApplier == null)
            {
                return false;
            }
            _pendingConfirmationWorldId = null;

            // Preflight target existence in runtime world service
            if (_worldService != null && !_worldService.TryGetWorld(targetWorldId, out _))
            {
                Debug.LogWarning($"[LobbyWorldCustomizationDataController] Target world '{targetWorldId}' not found in IWorldService.");
                return false;
            }

            var currentState = _cloudService != null ? _cloudService.State : null;
            string currentLocalId = _worldService != null ? _worldService.SelectedWorldId : null;
            bool isTargetLocalOnly = IsUndeployedZeroRequirementWorld(targetWorldId, currentState);
            bool isTargetZeroReqOrDefault = _catalog != null &&
                                            _catalog.TryGetWorld(targetWorldId, out var targetDef) &&
                                            targetDef != null &&
                                            (string.Equals(_catalog.DefaultWorldId, targetDef.Id, StringComparison.Ordinal) ||
                                             string.Equals(targetDef.Id, "default", StringComparison.Ordinal) ||
                                             targetDef.Requirements == null ||
                                             targetDef.Requirements.Count == 0);
            bool isRestoringDefaultFromLocalOnly = !string.IsNullOrEmpty(currentLocalId) &&
                                                   IsUndeployedZeroRequirementWorld(currentLocalId, currentState) &&
                                                   currentState != null &&
                                                   currentState.HasAuthoritativeSnapshot &&
                                                   string.Equals(currentState.Snapshot.SelectedWorldId, targetWorldId, StringComparison.Ordinal);
            bool isOfflineZeroReqLocalApply = isTargetZeroReqOrDefault &&
                                              (_cloudService == null ||
                                               currentState == null ||
                                               !currentState.HasAuthoritativeSnapshot ||
                                               currentState.SyncState == CloudSyncState.Offline);

            if (!isTargetLocalOnly && !isRestoringDefaultFromLocalOnly && !isOfflineZeroReqLocalApply)
            {
                if (_cloudService == null || currentState == null || !currentState.HasAuthoritativeSnapshot)
                {
                    return false;
                }
            }

            var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;
            bool transactionSucceeded = false;

            _isBusy = true;
            _activeBusyState = WorldCustomizationLobbyPresentationState.Selecting;
            _overlayView?.SetCommandLock(true);
            RenderCurrent();

            try
            {
                if (isTargetLocalOnly || isRestoringDefaultFromLocalOnly || isOfflineZeroReqLocalApply)
                {
                    _activeBusyState = WorldCustomizationLobbyPresentationState.ApplyingLocalWorld;
                    RenderCurrent();

                    bool localOnlySuccess = await _selectionApplier.ApplySelectionAsync(targetWorldId, ct);
                    if (!localOnlySuccess)
                    {
                        _activeBusyState = WorldCustomizationLobbyPresentationState.LocalApplyFailed;
                        return false;
                    }

                    _activeBusyState = null;
                    _busyErrorMessage = null;
                    transactionSucceeded = true;
                    return true;
                }

                string previousServerWorldId = currentState.Snapshot.SelectedWorldId;
                long expectedRevision = currentState.Snapshot.WorldStateRevision;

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
                transactionSucceeded = true;
                return true;
            }
            finally
            {
                _isBusy = false;
                _activeBusyState = null;
                _overlayView?.SetCommandLock(false);
                RenderCurrent();

                if (transactionSucceeded && _isOverlayOpen && !ct.IsCancellationRequested)
                {
                    _overlayView?.ForceCloseImmediate();
                }
            }
        }

        public void RenderCurrent()
        {
            if (_overlayView == null || _mapper == null) return;

            string localAppliedId = _worldService != null ? _worldService.SelectedWorldId : null;
            var cloudState = _cloudService != null ? _cloudService.State : null;
            bool preferLocalSelection = _worldService != null && _worldService.HasPersistedSelection;

            var viewData = _mapper.Map(
                _catalog,
                cloudState,
                localAppliedId,
                _currentCarouselIndex,
                _isBusy,
                _activeBusyState,
                _busyErrorMessage,
                preferLocalSelection);

            _overlayView.Render(viewData);
        }

        private string GetEffectiveSelectedWorldId()
        {
            var state = _cloudService != null ? _cloudService.State : null;
            string localId = _worldService != null ? _worldService.SelectedWorldId : null;

            if (ShouldPreserveLocalSelection(localId, state))
            {
                return localId;
            }

            if (state != null && state.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(state.Snapshot.SelectedWorldId))
            {
                return state.Snapshot.SelectedWorldId;
            }

            if (!string.IsNullOrEmpty(localId))
            {
                return localId;
            }

            return _catalog != null ? _catalog.DefaultWorldId : "default";
        }

        private void SyncIndexToActiveWorld()
        {
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            string activeId = GetEffectiveSelectedWorldId();

            if (!string.IsNullOrEmpty(activeId))
            {
                for (int i = 0; i < _catalog.Worlds.Count; i++)
                {
                    if (_catalog.Worlds[i] != null &&
                        string.Equals(_catalog.Worlds[i].Id, activeId, StringComparison.Ordinal))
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
