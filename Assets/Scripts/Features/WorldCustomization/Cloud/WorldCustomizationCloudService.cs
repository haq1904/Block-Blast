using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.CloudServices.Retry;
using BlockBlast.Features.PlayerSession;
using BlockBlast.Features.WorldCustomization.Cloud.Gateway;
using BlockBlast.Features.WorldCustomization.Cloud.Mapping;
using BlockBlast.Features.WorldCustomization.Cloud.Persistence;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public sealed partial class WorldCustomizationCloudService : IWorldCustomizationCloudService, IDisposable
    {
        private readonly ICloudInitializationService _initService;
        private readonly IWorldCustomizationCloudGateway _gateway;
        private readonly WorldCustomizationContractMapper _mapper;
        private readonly IWorldCustomizationSnapshotCache _cache;
        private readonly IWorldCustomizationClientMetadataProvider _metadata;
        private readonly ICloudRetryDelay _retryDelay;

        private readonly SemaphoreSlim _operationGate = new(1, 1);
        private readonly object _syncRoot = new();

        private Task<CloudOperationResult<WorldCustomizationSnapshot>> _currentSyncTask;
        private WorldCustomizationCloudState _state;
        private long _identityGeneration;
        private long _invalidationGeneration;
        private long _requiredGameCenterRevision;

        public event Action<WorldCustomizationCloudState> StateChanged;

        public WorldCustomizationCloudState State
        {
            get
            {
                lock (_syncRoot)
                {
                    return _state;
                }
            }
        }

        public WorldCustomizationCloudService(
            ICloudInitializationService initService,
            IWorldCustomizationCloudGateway gateway,
            IWorldCustomizationSnapshotCache cache,
            IWorldCustomizationClientMetadataProvider metadata,
            ICloudRetryDelay retryDelay = null,
            WorldCustomizationContractMapper mapper = null)
        {
            _initService = initService ?? throw new ArgumentNullException(nameof(initService));
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
            _retryDelay = retryDelay ?? new TaskCloudRetryDelay();
            _mapper = mapper ?? new WorldCustomizationContractMapper();

            _state = WorldCustomizationCloudState.Unsynced(WorldCustomizationSnapshot.Empty, hasAuthoritativeSnapshot: false);
        }

        public void Invalidate(long minimumGameCenterRevision)
        {
            bool stateChanged = false;
            WorldCustomizationCloudState newState;

            lock (_syncRoot)
            {
                if (minimumGameCenterRevision > _requiredGameCenterRevision)
                {
                    _requiredGameCenterRevision = minimumGameCenterRevision;
                }

                _invalidationGeneration++;

                bool needsSync = !_state.HasAuthoritativeSnapshot ||
                                 _state.Snapshot.EvaluatedGameCenterRevision < _requiredGameCenterRevision;

                if (needsSync != _state.NeedsSync || _requiredGameCenterRevision != _state.RequiredGameCenterRevision)
                {
                    _state = new WorldCustomizationCloudState(
                        _state.SyncState,
                        _state.Snapshot,
                        _state.HasAuthoritativeSnapshot,
                        needsSync: true,
                        _requiredGameCenterRevision,
                        _state.ErrorCode);
                    stateChanged = true;
                }

                newState = _state;
            }

            if (stateChanged)
            {
                NotifyStateChanged(newState);
            }
        }

        public async Task<CloudOperationResult<WorldCustomizationSnapshot>> SyncAsync(
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                    CloudFailureKind.Cancelled,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.Cancelled);
            }

            Task<CloudOperationResult<WorldCustomizationSnapshot>> syncTask;
            lock (_syncRoot)
            {
                if (_currentSyncTask == null || _currentSyncTask.IsCompleted)
                {
                    _currentSyncTask = ExecuteSyncAsync();
                }

                syncTask = _currentSyncTask;
            }

            if (cancellationToken.CanBeCanceled)
            {
                var cancelTcs = new TaskCompletionSource<bool>();
                using (cancellationToken.Register(() => cancelTcs.TrySetResult(true)))
                {
                    var completedTask = await Task.WhenAny(syncTask, cancelTcs.Task);
                    if (completedTask == cancelTcs.Task)
                    {
                        return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                            CloudFailureKind.Cancelled,
                            false,
                            WorldCustomizationCloudConstants.ErrorCodes.Cancelled);
                    }
                }
            }

            return await syncTask;
        }

        private async Task<CloudOperationResult<WorldCustomizationSnapshot>> ExecuteSyncAsync()
        {
            await _operationGate.WaitAsync();
            try
            {
                long capturedIdentityGen;
                long capturedInvalidationGen;
                long capturedRequiredRevision;
                lock (_syncRoot)
                {
                    capturedIdentityGen = _identityGeneration;
                    capturedInvalidationGen = _invalidationGeneration;
                    capturedRequiredRevision = _requiredGameCenterRevision;
                }

                bool initialized = await _initService.InitializeAsync();
                if (!initialized || !TryResolveActiveScope(out var scope))
                {
                    var failResult = CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                        CloudFailureKind.AuthenticationUnavailable,
                        false,
                        WorldCustomizationCloudConstants.ErrorCodes.Unauthenticated);
                    UpdateFailedState(failResult.ErrorCode);
                    return failResult;
                }

                EnsureHydratedForScope(scope);

                UpdateSyncState(CloudSyncState.Synchronizing);

                var syncRequest = _mapper.CreateSyncRequest(
                    _metadata.ClientContentVersion,
                    _metadata.ClientAppVersion);

                CloudOperationResult<SyncWorldCustomizationResponse> gatewayResult = null;
                for (int attempt = 0; attempt < WorldCustomizationCloudConstants.MaxRetryAttempts; attempt++)
                {
                    gatewayResult = await _gateway.SyncWorldCustomizationAsync(syncRequest);
                    if (gatewayResult.IsSuccess)
                    {
                        break;
                    }

                    if (!gatewayResult.IsRetryable || attempt == WorldCustomizationCloudConstants.MaxRetryAttempts - 1)
                    {
                        break;
                    }

                    int delayMs = gatewayResult.RetryAfterSeconds.HasValue
                        ? Math.Min(gatewayResult.RetryAfterSeconds.Value * 1000, WorldCustomizationCloudConstants.MaxRetryAfterCapSeconds * 1000)
                        : (attempt == 0 ? WorldCustomizationCloudConstants.DefaultRetryDelay1Ms : WorldCustomizationCloudConstants.DefaultRetryDelay2Ms);

                    await _retryDelay.DelayAsync(delayMs);
                }

                lock (_syncRoot)
                {
                    if (capturedIdentityGen != _identityGeneration)
                    {
                        return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                            CloudFailureKind.Unknown,
                            false,
                            WorldCustomizationCloudConstants.ErrorCodes.StaleResponse);
                    }
                }

                if (!gatewayResult.IsSuccess)
                {
                    UpdateFailedState(gatewayResult.ErrorCode);
                    return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                        gatewayResult.FailureKind,
                        gatewayResult.IsRetryable,
                        gatewayResult.ErrorCode,
                        gatewayResult.RetryAfterSeconds);
                }

                var response = gatewayResult.Value;
                if (response.Status != SyncWorldCustomizationStatus.Success)
                {
                    string errCode = response.ErrorCode ?? "REJECTED";
                    UpdateFailedState(errCode);
                    return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                        CloudFailureKind.InvalidResponse,
                        false,
                        errCode);
                }

                if (!_mapper.TryMapSnapshot(response.Snapshot, out var mappedSnapshot, out var mappingError))
                {
                    UpdateFailedState(WorldCustomizationCloudConstants.ErrorCodes.InvalidResponse);
                    return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                        CloudFailureKind.InvalidResponse,
                        false,
                        WorldCustomizationCloudConstants.ErrorCodes.InvalidResponse);
                }

                SaveToActiveScopeCache(scope, mappedSnapshot);

                WorldCustomizationCloudState syncedState;
                lock (_syncRoot)
                {
                    bool stillNeedsSync = mappedSnapshot.EvaluatedGameCenterRevision < _requiredGameCenterRevision ||
                                          capturedInvalidationGen != _invalidationGeneration;

                    _state = WorldCustomizationCloudState.Synced(
                        mappedSnapshot,
                        needsSync: stillNeedsSync,
                        requiredGameCenterRevision: _requiredGameCenterRevision);
                    syncedState = _state;
                }

                NotifyStateChanged(syncedState);
                return CloudOperationResult<WorldCustomizationSnapshot>.Success(mappedSnapshot);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        public async Task<CloudOperationResult<WorldSelectionCommandResult>> SelectWorldAsync(
            string worldId,
            long expectedWorldStateRevision,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(worldId))
            {
                return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                    CloudFailureKind.InvalidPayload,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.InvalidPayload);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                    CloudFailureKind.Cancelled,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.Cancelled);
            }

            long capturedIdentityGen;
            WorldCustomizationCacheScope scope;
            lock (_syncRoot)
            {
                capturedIdentityGen = _identityGeneration;
                if (!_state.HasAuthoritativeSnapshot)
                {
                    return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                        CloudFailureKind.InvalidPayload,
                        false,
                        "NO_AUTHORITATIVE_SNAPSHOT");
                }

                if (_state.Snapshot.WorldStateRevision != expectedWorldStateRevision)
                {
                    var conflictResult = WorldSelectionCommandResult.Conflict(
                        worldId,
                        _state.Snapshot,
                        "WORLD_REVISION_CONFLICT",
                        $"Expected revision {expectedWorldStateRevision} does not match current snapshot revision {_state.Snapshot.WorldStateRevision}.");
                    return CloudOperationResult<WorldSelectionCommandResult>.Success(conflictResult);
                }

                if (!TryResolveActiveScope(out scope))
                {
                    return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                        CloudFailureKind.AuthenticationUnavailable,
                        false,
                        WorldCustomizationCloudConstants.ErrorCodes.Unauthenticated);
                }
            }

            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                var selectRequest = _mapper.CreateSelectRequest(
                    worldId,
                    expectedWorldStateRevision,
                    _metadata.ClientContentVersion,
                    _metadata.ClientAppVersion);

                CloudOperationResult<SelectWorldResponse> gatewayResult = null;
                for (int attempt = 0; attempt < WorldCustomizationCloudConstants.MaxRetryAttempts; attempt++)
                {
                    gatewayResult = await _gateway.SelectWorldAsync(selectRequest, cancellationToken);
                    if (gatewayResult.IsSuccess)
                    {
                        break;
                    }

                    if (!gatewayResult.IsRetryable || attempt == WorldCustomizationCloudConstants.MaxRetryAttempts - 1)
                    {
                        break;
                    }

                    int delayMs = gatewayResult.RetryAfterSeconds.HasValue
                        ? Math.Min(gatewayResult.RetryAfterSeconds.Value * 1000, WorldCustomizationCloudConstants.MaxRetryAfterCapSeconds * 1000)
                        : (attempt == 0 ? WorldCustomizationCloudConstants.DefaultRetryDelay1Ms : WorldCustomizationCloudConstants.DefaultRetryDelay2Ms);

                    await _retryDelay.DelayAsync(delayMs, cancellationToken);
                }

                lock (_syncRoot)
                {
                    if (capturedIdentityGen != _identityGeneration)
                    {
                        return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                            CloudFailureKind.Unknown,
                            false,
                            WorldCustomizationCloudConstants.ErrorCodes.StaleResponse);
                    }
                }

                if (!gatewayResult.IsSuccess)
                {
                    return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                        gatewayResult.FailureKind,
                        gatewayResult.IsRetryable,
                        gatewayResult.ErrorCode,
                        gatewayResult.RetryAfterSeconds);
                }

                var response = gatewayResult.Value;
                if (!_mapper.TryMapSelectResult(response, worldId, out var commandResult, out var mapError))
                {
                    return CloudOperationResult<WorldSelectionCommandResult>.Failure(
                        CloudFailureKind.InvalidResponse,
                        false,
                        WorldCustomizationCloudConstants.ErrorCodes.InvalidResponse);
                }

                if (commandResult.Snapshot != null)
                {
                    SaveToActiveScopeCache(scope, commandResult.Snapshot);

                    WorldCustomizationCloudState updatedState;
                    lock (_syncRoot)
                    {
                        bool stillNeedsSync = commandResult.Snapshot.EvaluatedGameCenterRevision < _requiredGameCenterRevision;
                        _state = WorldCustomizationCloudState.Synced(
                            commandResult.Snapshot,
                            needsSync: stillNeedsSync,
                            requiredGameCenterRevision: _requiredGameCenterRevision);
                        updatedState = _state;
                    }

                    NotifyStateChanged(updatedState);
                }

                return CloudOperationResult<WorldSelectionCommandResult>.Success(commandResult);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private void UpdateSyncState(CloudSyncState syncState)
        {
            WorldCustomizationCloudState updated;
            lock (_syncRoot)
            {
                _state = new WorldCustomizationCloudState(
                    syncState,
                    _state.Snapshot,
                    _state.HasAuthoritativeSnapshot,
                    _state.NeedsSync,
                    _state.RequiredGameCenterRevision,
                    _state.ErrorCode);
                updated = _state;
            }

            NotifyStateChanged(updated);
        }

        private void UpdateFailedState(string errorCode)
        {
            WorldCustomizationCloudState updated;
            lock (_syncRoot)
            {
                _state = WorldCustomizationCloudState.Failed(
                    _state.Snapshot,
                    _state.HasAuthoritativeSnapshot,
                    errorCode,
                    needsSync: true,
                    requiredGameCenterRevision: _requiredGameCenterRevision);
                updated = _state;
            }

            NotifyStateChanged(updated);
        }

        private void NotifyStateChanged(WorldCustomizationCloudState newState)
        {
            try
            {
                StateChanged?.Invoke(newState);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
            }
        }

        public void Dispose()
        {
            _operationGate?.Dispose();
        }
    }
}
