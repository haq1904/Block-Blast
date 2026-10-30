using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace CubePuzzle3DPlayerData.WorldCustomization.Persistence;

public sealed class CloudSaveWorldCustomizationStateStore : IWorldCustomizationStateStore
{
    private readonly ILogger? _logger;

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public CloudSaveWorldCustomizationStateStore(ILogger? logger = null)
    {
        _logger = logger;
    }

    public async Task<WorldCustomizationStateLoadResult> LoadAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        CancellationToken ct = default)
    {
        try
        {
            var response = await gameApiClient.CloudSaveData.GetProtectedItemsAsync(
                context,
                context.ServiceToken,
                context.ProjectId,
                context.PlayerId!,
                new List<string> { WorldCustomizationConstants.ProtectedDataKey },
                string.Empty,
                ct);

            var items = response.Data?.Results;
            if (items == null || items.Count == 0)
            {
                return WorldCustomizationStateLoadResult.Missing();
            }

            Item? targetItem = null;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].Key, WorldCustomizationConstants.ProtectedDataKey, StringComparison.Ordinal))
                {
                    targetItem = items[i];
                    break;
                }
            }

            if (targetItem == null || targetItem.Value == null)
            {
                return WorldCustomizationStateLoadResult.Missing();
            }

            string? jsonStr = targetItem.Value switch
            {
                string s => s,
                _ => JsonSerializer.Serialize(targetItem.Value, s_jsonOptions)
            };

            if (string.IsNullOrWhiteSpace(jsonStr))
            {
                return WorldCustomizationStateLoadResult.Missing();
            }

            StoredWorldCustomizationState? state;
            try
            {
                state = JsonSerializer.Deserialize<StoredWorldCustomizationState>(jsonStr, s_jsonOptions);
            }
            catch (Exception)
            {
                _logger?.LogWarning("Failed to deserialize stored world customization state: corrupt JSON");
                return WorldCustomizationStateLoadResult.Fail(WorldCustomizationErrors.WorldStateCorrupt);
            }

            if (!WorldCustomizationStateValidator.Validate(state, out string? errorCode))
            {
                _logger?.LogWarning("Invalid stored world customization state: {ErrorCode}", errorCode);
                return WorldCustomizationStateLoadResult.Fail(errorCode ?? WorldCustomizationErrors.WorldStateCorrupt);
            }

            return WorldCustomizationStateLoadResult.Success(state!, targetItem.WriteLock);
        }
        catch (ApiException ex)
        {
            _logger?.LogError("CloudSave load failed with status code {StatusCode}", ex.Response?.StatusCode);
            throw;
        }
    }

    public async Task<WorldCustomizationStateSaveResult> SaveAsync(
        IExecutionContext context,
        IGameApiClient gameApiClient,
        StoredWorldCustomizationState state,
        string? writeLock,
        CancellationToken ct = default)
    {
        try
        {
            string json = JsonSerializer.Serialize(state, s_jsonOptions);
            var setBody = new SetItemBody(WorldCustomizationConstants.ProtectedDataKey, json, writeLock ?? string.Empty);

            await gameApiClient.CloudSaveData.SetProtectedItemAsync(
                context,
                context.ServiceToken,
                context.ProjectId,
                context.PlayerId!,
                setBody,
                ct);

            return WorldCustomizationStateSaveResult.Success();
        }
        catch (ApiException ex) when (ex.Response != null && (int)ex.Response.StatusCode == 409)
        {
            _logger?.LogInformation("CloudSave write conflict (409) encountered for world customization");
            return WorldCustomizationStateSaveResult.Conflict();
        }
        catch (ApiException ex)
        {
            _logger?.LogError("CloudSave save failed with status code {StatusCode}", ex.Response?.StatusCode);
            throw;
        }
    }
}
