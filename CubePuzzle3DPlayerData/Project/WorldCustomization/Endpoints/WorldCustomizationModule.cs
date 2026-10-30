using System;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using CubePuzzle3DPlayerData.WorldCustomization.Persistence;
using CubePuzzle3DPlayerData.WorldCustomization.Progress;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.WorldCustomization.Endpoints;

public sealed class WorldCustomizationModule
{
    private readonly IWorldCustomizationCatalogProvider _catalogProvider;
    private readonly IPlayerProgressSourceReader _progressReader;
    private readonly IWorldCustomizationStateStore _stateStore;
    private readonly IWorldCustomizationClock _clock;
    private readonly ILogger<WorldCustomizationModule>? _logger;

    public WorldCustomizationModule(
        IWorldCustomizationCatalogProvider catalogProvider,
        IPlayerProgressSourceReader progressReader,
        IWorldCustomizationStateStore stateStore,
        ILogger<WorldCustomizationModule>? logger = null)
        : this(catalogProvider, progressReader, stateStore, new SystemWorldCustomizationClock(), logger)
    {
    }

    public WorldCustomizationModule(
        IWorldCustomizationCatalogProvider catalogProvider,
        IPlayerProgressSourceReader progressReader,
        IWorldCustomizationStateStore stateStore,
        IWorldCustomizationClock clock,
        ILogger<WorldCustomizationModule>? logger = null)
    {
        _catalogProvider = catalogProvider ?? throw new ArgumentNullException(nameof(catalogProvider));
        _progressReader = progressReader ?? throw new ArgumentNullException(nameof(progressReader));
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger;
    }

    [CloudCodeFunction(WorldCustomizationConstants.SyncFunctionName)]
    public async Task<SyncWorldCustomizationResponse> SyncWorldCustomization(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        SyncWorldCustomizationRequest request)
    {
        var (isValid, validationError) = WorldCustomizationRequestValidator.ValidateSync(context, request);
        if (!isValid)
        {
            _logger?.LogWarning("SyncWorldCustomization validation rejected: {ErrorCode}", validationError);
            return SyncWorldCustomizationResponse.Rejected(validationError!);
        }

        WorldCustomizationServerCatalog catalog;
        try
        {
            catalog = _catalogProvider.GetCatalog();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to load world customization catalog");
            return SyncWorldCustomizationResponse.RetryableFailure(WorldCustomizationErrors.ServerCatalogInvalid);
        }

        for (int attempt = 1; attempt <= WorldCustomizationConstants.MaxWriteConflictAttempts; attempt++)
        {
            if (attempt > 1)
            {
                int delayMs = attempt == 2
                    ? WorldCustomizationConstants.ConflictRetryDelayMs1
                    : WorldCustomizationConstants.ConflictRetryDelayMs2;
                await Task.Delay(delayMs);
            }

            long now = _clock.UtcNowUnixSeconds;

            var progressResult = await _progressReader.ReadAsync(context, gameApiClient);
            if (!progressResult.IsSuccess)
            {
                _logger?.LogWarning("Failed to read progress: {ErrorCode}", progressResult.ErrorCode);
                return SyncWorldCustomizationResponse.RetryableFailure(progressResult.ErrorCode!);
            }

            var progress = progressResult.Snapshot;
            var loadResult = await _stateStore.LoadAsync(context, gameApiClient);

            if (!loadResult.IsSuccess && !loadResult.IsMissing)
            {
                _logger?.LogWarning("Failed to load world state: {ErrorCode}", loadResult.ErrorCode);
                return SyncWorldCustomizationResponse.RetryableFailure(loadResult.ErrorCode!);
            }

            StoredWorldCustomizationState current;
            string? writeLock;

            if (loadResult.IsMissing)
            {
                current = StoredWorldCustomizationState.CreateDefault(now, catalog.ServerCatalogVersion);
                writeLock = null;
            }
            else
            {
                current = loadResult.State!;
                writeLock = loadResult.WriteLock;
            }

            var reconcileResult = WorldCustomizationReconciler.Reconcile(current, catalog, progress, now);

            if (loadResult.IsMissing)
            {
                reconcileResult.Candidate.Revision = 1;
                var saveResult = await _stateStore.SaveAsync(context, gameApiClient, reconcileResult.Candidate, writeLock);
                if (saveResult.IsConflict)
                {
                    continue;
                }

                if (!saveResult.IsSuccess)
                {
                    return SyncWorldCustomizationResponse.RetryableFailure(saveResult.ErrorCode ?? WorldCustomizationErrors.ServiceUnavailable);
                }

                var snapshot = WorldCustomizationResponseFactory.CreateSnapshot(reconcileResult.Candidate, catalog, progress, now);
                return SyncWorldCustomizationResponse.Success(snapshot);
            }

            if (!reconcileResult.HasChanges)
            {
                var snapshot = WorldCustomizationResponseFactory.CreateSnapshot(current, catalog, progress, now);
                return SyncWorldCustomizationResponse.Success(snapshot);
            }

            reconcileResult.Candidate.Revision = current.Revision + 1;
            var mutateSaveResult = await _stateStore.SaveAsync(context, gameApiClient, reconcileResult.Candidate, writeLock);
            if (mutateSaveResult.IsConflict)
            {
                continue;
            }

            if (!mutateSaveResult.IsSuccess)
            {
                return SyncWorldCustomizationResponse.RetryableFailure(mutateSaveResult.ErrorCode ?? WorldCustomizationErrors.ServiceUnavailable);
            }

            var mutatedSnapshot = WorldCustomizationResponseFactory.CreateSnapshot(reconcileResult.Candidate, catalog, progress, now);
            return SyncWorldCustomizationResponse.Success(mutatedSnapshot);
        }

        _logger?.LogWarning("SyncWorldCustomization write conflict retry exhausted");
        return SyncWorldCustomizationResponse.RetryableFailure(WorldCustomizationErrors.WriteConflictRetryExhausted);
    }

    [CloudCodeFunction(WorldCustomizationConstants.SelectFunctionName)]
    public async Task<SelectWorldResponse> SelectWorld(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        SelectWorldRequest request)
    {
        var (isValid, validationError) = WorldCustomizationRequestValidator.ValidateSelect(context, request);
        if (!isValid)
        {
            _logger?.LogWarning("SelectWorld validation rejected: {ErrorCode}", validationError);
            return SelectWorldResponse.Rejected(validationError!);
        }

        WorldCustomizationServerCatalog catalog;
        try
        {
            catalog = _catalogProvider.GetCatalog();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to load world customization catalog");
            return SelectWorldResponse.RetryableFailure(WorldCustomizationErrors.ServerCatalogInvalid);
        }

        for (int attempt = 1; attempt <= WorldCustomizationConstants.MaxWriteConflictAttempts; attempt++)
        {
            if (attempt > 1)
            {
                int delayMs = attempt == 2
                    ? WorldCustomizationConstants.ConflictRetryDelayMs1
                    : WorldCustomizationConstants.ConflictRetryDelayMs2;
                await Task.Delay(delayMs);
            }

            long now = _clock.UtcNowUnixSeconds;

            var progressResult = await _progressReader.ReadAsync(context, gameApiClient);
            if (!progressResult.IsSuccess)
            {
                _logger?.LogWarning("Failed to read progress: {ErrorCode}", progressResult.ErrorCode);
                return SelectWorldResponse.RetryableFailure(progressResult.ErrorCode!);
            }

            var progress = progressResult.Snapshot;
            var loadResult = await _stateStore.LoadAsync(context, gameApiClient);

            if (!loadResult.IsSuccess && !loadResult.IsMissing)
            {
                _logger?.LogWarning("Failed to load world state: {ErrorCode}", loadResult.ErrorCode);
                return SelectWorldResponse.RetryableFailure(loadResult.ErrorCode!);
            }

            StoredWorldCustomizationState current;
            string? writeLock;

            if (loadResult.IsMissing)
            {
                current = StoredWorldCustomizationState.CreateDefault(now, catalog.ServerCatalogVersion);
                writeLock = null;
            }
            else
            {
                current = loadResult.State!;
                writeLock = loadResult.WriteLock;
            }

            if (request.ExpectedWorldStateRevision != current.Revision)
            {
                _logger?.LogInformation(
                    "SelectWorld expected revision {Expected} differs from current {Current}",
                    request.ExpectedWorldStateRevision,
                    current.Revision);

                var conflictSnapshot = WorldCustomizationResponseFactory.CreateSnapshot(current, catalog, progress, now);
                return SelectWorldResponse.Conflict(conflictSnapshot);
            }

            var reconcileResult = WorldCustomizationReconciler.Reconcile(current, catalog, progress, now);
            var candidate = reconcileResult.Candidate;

            var selectionResult = WorldSelectionCommand.Execute(
                candidate,
                catalog,
                request.WorldId,
                request.ClientContentVersion,
                now);

            if (selectionResult.Status == SelectWorldStatus.Rejected)
            {
                _logger?.LogWarning("SelectWorld rejected with code {ErrorCode}", selectionResult.ErrorCode);
                var rejectedSnapshot = WorldCustomizationResponseFactory.CreateSnapshot(current, catalog, progress, now);
                return SelectWorldResponse.Rejected(selectionResult.ErrorCode!, rejectedSnapshot);
            }

            if (selectionResult.Status == SelectWorldStatus.AlreadySelected &&
                !reconcileResult.HasChanges &&
                !loadResult.IsMissing)
            {
                var alreadySelectedSnapshot = WorldCustomizationResponseFactory.CreateSnapshot(current, catalog, progress, now);
                return SelectWorldResponse.AlreadySelected(alreadySelectedSnapshot);
            }

            candidate.Revision = loadResult.IsMissing ? 1 : current.Revision + 1;

            var saveResult = await _stateStore.SaveAsync(context, gameApiClient, candidate, writeLock);
            if (saveResult.IsConflict)
            {
                continue;
            }

            if (!saveResult.IsSuccess)
            {
                return SelectWorldResponse.RetryableFailure(saveResult.ErrorCode ?? WorldCustomizationErrors.ServiceUnavailable);
            }

            var finalSnapshot = WorldCustomizationResponseFactory.CreateSnapshot(candidate, catalog, progress, now);

            return selectionResult.Status == SelectWorldStatus.AlreadySelected
                ? SelectWorldResponse.AlreadySelected(finalSnapshot)
                : SelectWorldResponse.Selected(finalSnapshot);
        }

        _logger?.LogWarning("SelectWorld write conflict retry exhausted");
        return SelectWorldResponse.RetryableFailure(WorldCustomizationErrors.WriteConflictRetryExhausted);
    }
}
