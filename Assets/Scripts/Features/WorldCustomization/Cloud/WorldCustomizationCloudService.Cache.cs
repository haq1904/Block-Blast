using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.WorldCustomization.Cloud.Persistence;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public sealed partial class WorldCustomizationCloudService
    {
        private WorldCustomizationCacheScope? _activeScope;

        public WorldCustomizationCacheScope? ActiveScope
        {
            get
            {
                lock (_syncRoot)
                {
                    return _activeScope;
                }
            }
        }

        private bool TryResolveActiveScope(out WorldCustomizationCacheScope scope)
        {
            if (_initService.IsReady &&
                !string.IsNullOrWhiteSpace(_initService.EnvironmentName) &&
                !string.IsNullOrWhiteSpace(_initService.PlayerId))
            {
                try
                {
                    scope = new WorldCustomizationCacheScope(_initService.EnvironmentName, _initService.PlayerId);
                    return true;
                }
                catch
                {
                    scope = default;
                    return false;
                }
            }

            scope = default;
            return false;
        }

        private void EnsureHydratedForScope(WorldCustomizationCacheScope scope)
        {
            WorldCustomizationCloudState newState = null;

            lock (_syncRoot)
            {
                if (_activeScope.HasValue && _activeScope.Value == scope)
                {
                    return;
                }

                _activeScope = scope;

                if (_cache != null && _cache.TryLoad(scope, out var loaded) && loaded != null)
                {
                    bool needsSync = loaded.EvaluatedGameCenterRevision < _requiredGameCenterRevision;
                    _state = new WorldCustomizationCloudState(
                        CloudSyncState.Ready,
                        loaded,
                        hasAuthoritativeSnapshot: true,
                        needsSync: needsSync,
                        requiredGameCenterRevision: _requiredGameCenterRevision,
                        errorCode: null);
                    newState = _state;
                }
                else
                {
                    _state = WorldCustomizationCloudState.Unsynced(
                        WorldCustomizationSnapshot.Empty,
                        hasAuthoritativeSnapshot: false,
                        requiredGameCenterRevision: _requiredGameCenterRevision);
                    newState = _state;
                }
            }

            if (newState != null)
            {
                NotifyStateChanged(newState);
            }
        }

        private void SaveToActiveScopeCache(WorldCustomizationCacheScope scope, WorldCustomizationSnapshot snapshot)
        {
            if (_cache != null && snapshot != null)
            {
                _cache.Save(scope, snapshot);
            }
        }

        public async Task<CloudOperationResult<WorldCustomizationSnapshot>> ResetForIdentityChangeAsync(
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return CloudOperationResult<WorldCustomizationSnapshot>.Failure(
                    CloudFailureKind.Cancelled,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.Cancelled);
            }

            WorldCustomizationCloudState resetState;
            lock (_syncRoot)
            {
                _identityGeneration++;
                _invalidationGeneration++;
                _activeScope = null;
                _currentSyncTask = null;

                _state = WorldCustomizationCloudState.Unsynced(
                    WorldCustomizationSnapshot.Empty,
                    hasAuthoritativeSnapshot: false,
                    requiredGameCenterRevision: _requiredGameCenterRevision);
                resetState = _state;
            }

            NotifyStateChanged(resetState);

            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                return CloudOperationResult<WorldCustomizationSnapshot>.Success(WorldCustomizationSnapshot.Empty);
            }
            finally
            {
                _operationGate.Release();
            }
        }
    }
}
