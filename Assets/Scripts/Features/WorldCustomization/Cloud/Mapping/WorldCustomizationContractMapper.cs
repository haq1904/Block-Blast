using System;
using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Domain;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Cloud.Mapping
{
    public sealed class WorldCustomizationContractMapper
    {
        public bool TryMapSnapshot(
            WorldCustomizationSnapshotContract contract,
            out WorldCustomizationSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;

            if (contract == null)
            {
                error = "WorldCustomizationSnapshotContract is null.";
                return false;
            }

            if (contract.ProtocolVersion != WorldCustomizationCloudConstants.ProtocolVersion)
            {
                error = $"ProtocolVersion mismatch: expected {WorldCustomizationCloudConstants.ProtocolVersion}, got {contract.ProtocolVersion}.";
                return false;
            }

            if (contract.WorldStateRevision < 0)
            {
                error = $"WorldStateRevision cannot be negative: {contract.WorldStateRevision}.";
                return false;
            }

            if (contract.EvaluatedGameCenterRevision < 0)
            {
                error = $"EvaluatedGameCenterRevision cannot be negative: {contract.EvaluatedGameCenterRevision}.";
                return false;
            }

            if (contract.ServerCatalogVersion < 0)
            {
                error = $"ServerCatalogVersion cannot be negative: {contract.ServerCatalogVersion}.";
                return false;
            }

            if (contract.EvaluatedAtUnixSeconds < 0)
            {
                error = $"EvaluatedAtUnixSeconds cannot be negative: {contract.EvaluatedAtUnixSeconds}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(contract.SelectedWorldId))
            {
                error = "SelectedWorldId cannot be null, empty, or whitespace.";
                return false;
            }

            if (contract.Worlds == null)
            {
                error = "Worlds list cannot be null.";
                return false;
            }

            var seenWorldIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mappedWorlds = new List<WorldCustomizationSnapshotItem>(contract.Worlds.Count);
            bool foundSelectedWorld = false;

            for (int i = 0; i < contract.Worlds.Count; i++)
            {
                var worldContract = contract.Worlds[i];
                if (worldContract == null)
                {
                    error = $"World item at index {i} is null.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(worldContract.WorldId))
                {
                    error = $"WorldId at index {i} is null, empty, or whitespace.";
                    return false;
                }

                if (!seenWorldIds.Add(worldContract.WorldId))
                {
                    error = $"Duplicate WorldId '{worldContract.WorldId}' at index {i}.";
                    return false;
                }

                if (worldContract.MinimumClientContentVersion < 1)
                {
                    error = $"MinimumClientContentVersion for world '{worldContract.WorldId}' must be >= 1, was {worldContract.MinimumClientContentVersion}.";
                    return false;
                }

                if (string.Equals(worldContract.WorldId, contract.SelectedWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    foundSelectedWorld = true;
                    if (!worldContract.IsUnlocked)
                    {
                        error = $"Selected world '{worldContract.WorldId}' is not marked as unlocked.";
                        return false;
                    }
                }

                if (worldContract.Requirements == null)
                {
                    error = $"Requirements list for world '{worldContract.WorldId}' is null.";
                    return false;
                }

                var seenRequirementIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var mappedRequirements = new List<WorldCustomizationSnapshotRequirementItem>(worldContract.Requirements.Count);

                for (int j = 0; j < worldContract.Requirements.Count; j++)
                {
                    var reqContract = worldContract.Requirements[j];
                    if (reqContract == null)
                    {
                        error = $"Requirement item at index {j} in world '{worldContract.WorldId}' is null.";
                        return false;
                    }

                    if (string.IsNullOrWhiteSpace(reqContract.RequirementId))
                    {
                        error = $"RequirementId at index {j} in world '{worldContract.WorldId}' is null, empty, or whitespace.";
                        return false;
                    }

                    if (!seenRequirementIds.Add(reqContract.RequirementId))
                    {
                        error = $"Duplicate RequirementId '{reqContract.RequirementId}' in world '{worldContract.WorldId}'.";
                        return false;
                    }

                    if (reqContract.TargetValue <= 0)
                    {
                        error = $"TargetValue for requirement '{reqContract.RequirementId}' must be > 0, was {reqContract.TargetValue}.";
                        return false;
                    }

                    if (reqContract.CurrentValue < 0)
                    {
                        error = $"CurrentValue for requirement '{reqContract.RequirementId}' cannot be negative: {reqContract.CurrentValue}.";
                        return false;
                    }

                    bool expectedCompleted = reqContract.CurrentValue >= reqContract.TargetValue;
                    if (reqContract.IsCompleted != expectedCompleted)
                    {
                        error = $"IsCompleted consistency mismatch for '{reqContract.RequirementId}': IsCompleted={reqContract.IsCompleted}, CurrentValue={reqContract.CurrentValue}, TargetValue={reqContract.TargetValue}.";
                        return false;
                    }

                    mappedRequirements.Add(new WorldCustomizationSnapshotRequirementItem(
                        reqContract.RequirementId,
                        reqContract.CurrentValue,
                        reqContract.TargetValue,
                        reqContract.IsCompleted));
                }

                mappedWorlds.Add(new WorldCustomizationSnapshotItem(
                    worldContract.WorldId,
                    worldContract.MinimumClientContentVersion,
                    worldContract.IsUnlocked,
                    mappedRequirements));
            }

            if (!foundSelectedWorld)
            {
                error = $"SelectedWorldId '{contract.SelectedWorldId}' was not found in Worlds list.";
                return false;
            }

            snapshot = new WorldCustomizationSnapshot(
                contract.ProtocolVersion,
                contract.ServerCatalogVersion,
                contract.WorldStateRevision,
                contract.EvaluatedGameCenterRevision,
                contract.SelectedWorldId,
                contract.EvaluatedAtUnixSeconds,
                mappedWorlds);

            return true;
        }

        public bool TryMapSelectResult(
            SelectWorldResponse response,
            string requestedWorldId,
            out WorldSelectionCommandResult result,
            out string error)
        {
            result = null;
            error = null;

            if (response == null)
            {
                error = "SelectWorldResponse is null.";
                return false;
            }

            WorldCustomizationSnapshot snapshot = null;
            if (response.Snapshot != null)
            {
                if (!TryMapSnapshot(response.Snapshot, out snapshot, out error))
                {
                    return false;
                }
            }

            switch (response.Status)
            {
                case SelectWorldStatus.Selected:
                    if (snapshot == null)
                    {
                        error = "Snapshot is required when SelectWorldStatus is Selected.";
                        return false;
                    }

                    result = WorldSelectionCommandResult.Selected(requestedWorldId, snapshot);
                    return true;

                case SelectWorldStatus.AlreadySelected:
                    if (snapshot == null)
                    {
                        error = "Snapshot is required when SelectWorldStatus is AlreadySelected.";
                        return false;
                    }

                    result = WorldSelectionCommandResult.AlreadySelected(requestedWorldId, snapshot);
                    return true;

                case SelectWorldStatus.Conflict:
                    if (snapshot == null)
                    {
                        error = "Snapshot is required when SelectWorldStatus is Conflict.";
                        return false;
                    }

                    result = WorldSelectionCommandResult.Conflict(
                        requestedWorldId,
                        snapshot,
                        response.ErrorCode ?? "WORLD_REVISION_CONFLICT",
                        "Selection conflict with newer server revision.");
                    return true;

                case SelectWorldStatus.Rejected:
                    string code = response.ErrorCode ?? "REJECTED";
                    if (string.Equals(code, "WORLD_LOCKED", StringComparison.OrdinalIgnoreCase))
                    {
                        result = WorldSelectionCommandResult.Locked(requestedWorldId, snapshot, "Selected world is locked.");
                    }
                    else if (string.Equals(code, "WORLD_INACTIVE", StringComparison.OrdinalIgnoreCase))
                    {
                        result = WorldSelectionCommandResult.Inactive(requestedWorldId, snapshot, "Selected world is inactive.");
                    }
                    else if (string.Equals(code, "CLIENT_CONTENT_VERSION_MISMATCH", StringComparison.OrdinalIgnoreCase))
                    {
                        result = WorldSelectionCommandResult.ClientUpdateRequired(requestedWorldId, snapshot, "Client content update required.");
                    }
                    else
                    {
                        result = WorldSelectionCommandResult.Failed(requestedWorldId, snapshot, code, "Selection was rejected by server.");
                    }

                    return true;

                case SelectWorldStatus.RetryableFailure:
                    result = WorldSelectionCommandResult.Failed(
                        requestedWorldId,
                        snapshot,
                        response.ErrorCode ?? "RETRYABLE_FAILURE",
                        "Retryable failure from server.");
                    return true;

                default:
                    error = $"Unknown SelectWorldStatus '{(int)response.Status}'.";
                    return false;
            }
        }

        public SyncWorldCustomizationRequest CreateSyncRequest(int clientContentVersion, string clientAppVersion = null)
        {
            return new SyncWorldCustomizationRequest
            {
                ProtocolVersion = WorldCustomizationCloudConstants.ProtocolVersion,
                ClientContentVersion = clientContentVersion
            };
        }

        public SelectWorldRequest CreateSelectRequest(
            string worldId,
            long expectedWorldStateRevision,
            int clientContentVersion,
            string clientAppVersion = null)
        {
            return new SelectWorldRequest
            {
                ProtocolVersion = WorldCustomizationCloudConstants.ProtocolVersion,
                WorldId = worldId ?? string.Empty,
                ExpectedWorldStateRevision = expectedWorldStateRevision,
                ClientContentVersion = clientContentVersion
            };
        }
    }
}
 