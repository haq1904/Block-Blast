using System;
using System.Collections.Generic;
using System.Globalization;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.PlayerData;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Content;
using BlockBlast.Features.WorldCustomization.Domain;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    public sealed class WorldCustomizationLobbyMapper
    {
        public WorldCustomizationLobbyViewData Map(
            WorldCatalogSO catalog,
            WorldCustomizationCloudState cloudState,
            string localAppliedWorldId,
            int requestedIndex,
            bool isBusy,
            WorldCustomizationLobbyPresentationState? busyState = null,
            string overrideErrorMessage = null,
            bool preferLocalAppliedSelection = false,
            PlayerStats fallbackLifetimeStats = null,
            bool allowDevUnlockAll = false)
        {
            if (catalog == null || catalog.Worlds == null || catalog.Worlds.Count == 0)
            {
                return new WorldCustomizationLobbyViewData(
                    WorldCustomizationLobbyPresentationState.Empty,
                    currentIndex: 0,
                    totalCount: 0,
                    currentItem: null,
                    canNavigate: false,
                    canClose: !isBusy,
                    isBusy: isBusy,
                    errorMessage: "Catalog is empty.");
            }

            var snapshot = cloudState?.Snapshot ?? WorldCustomizationSnapshot.Empty;
            bool hasAuthSnapshot = cloudState != null && cloudState.HasAuthoritativeSnapshot;
            bool isLocalSelectionUndeployed = !string.IsNullOrEmpty(localAppliedWorldId) &&
                                              IsZeroRequirementCatalogWorld(catalog, localAppliedWorldId) &&
                                              (!hasAuthSnapshot || !snapshot.TryGetWorld(localAppliedWorldId, out _));
            bool useLocalSelection = (preferLocalAppliedSelection || isLocalSelectionUndeployed) && !string.IsNullOrEmpty(localAppliedWorldId);
            string serverSelectedId = (hasAuthSnapshot && !useLocalSelection)
                ? snapshot.SelectedWorldId
                : (localAppliedWorldId ?? "default");

            // Evaluate presentation state
            WorldCustomizationLobbyPresentationState state;
            string errorMessage = overrideErrorMessage ?? cloudState?.ErrorCode;

            if (busyState.HasValue)
            {
                state = busyState.Value;
            }
            else if (!hasAuthSnapshot && cloudState != null && cloudState.SyncState == CloudSyncState.Error)
            {
                state = string.Equals(cloudState.ErrorCode, CloudErrorCodes.FeatureUnavailable, StringComparison.Ordinal)
                    ? WorldCustomizationLobbyPresentationState.FeatureUnavailable
                    : WorldCustomizationLobbyPresentationState.ErrorNoCache;
            }
            else
            {
                // Validate content compatibility and requirement set
                if (CheckUpdateRequired(catalog, snapshot, hasAuthSnapshot))
                {
                    state = WorldCustomizationLobbyPresentationState.UpdateRequired;
                }
                else if (CheckContentMismatch(catalog, snapshot, hasAuthSnapshot))
                {
                    state = WorldCustomizationLobbyPresentationState.ContentMismatch;
                }
                else if (cloudState != null && cloudState.SyncState == CloudSyncState.Offline)
                {
                    state = WorldCustomizationLobbyPresentationState.OfflineCached;
                }
                else if (cloudState != null && cloudState.SyncState == CloudSyncState.Synchronizing)
                {
                    state = WorldCustomizationLobbyPresentationState.CachedSyncing;
                }
                else
                {
                    state = WorldCustomizationLobbyPresentationState.Ready;
                }
            }

            // Build carousel items
            var definitions = catalog.Worlds;
            var carouselItems = new List<WorldCustomizationCarouselItemViewData>(definitions.Count);

            bool isSystemActionable = (state == WorldCustomizationLobbyPresentationState.Ready ||
                                       state == WorldCustomizationLobbyPresentationState.CachedSyncing) && !isBusy;
            bool isLocalZeroReqActionable = !isBusy &&
                                            state != WorldCustomizationLobbyPresentationState.OfflineCached &&
                                            state != WorldCustomizationLobbyPresentationState.ContentMismatch &&
                                            state != WorldCustomizationLobbyPresentationState.UpdateRequired;

            for (int i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def == null) continue;

                string worldId = def.Id;
                bool isDefault = string.Equals(catalog.DefaultWorldId, worldId, StringComparison.Ordinal) ||
                                 string.Equals(worldId, "default", StringComparison.Ordinal);
                bool hasLocalRequirements = def.Requirements != null && def.Requirements.Count > 0;

                WorldCustomizationSnapshotItem snapshotItem = null;
                if (hasAuthSnapshot)
                {
                    snapshot.TryGetWorld(worldId, out snapshotItem);
                }

                bool isUndeployedZeroReq = !hasLocalRequirements && snapshotItem == null;
                bool isPendingServerUpgrade = snapshotItem == null || def.MinimumClientContentVersion > snapshotItem.MinimumClientContentVersion;
                var requirementRowData = BuildRequirementRowData(def, snapshotItem, isPendingServerUpgrade, fallbackLifetimeStats);

                bool allLocalRequirementsMet = !hasLocalRequirements;
                if (hasLocalRequirements && requirementRowData.Count > 0)
                {
                    allLocalRequirementsMet = true;
                    for (int r = 0; r < requirementRowData.Count; r++)
                    {
                        if (!requirementRowData[r].IsCompleted)
                        {
                            allLocalRequirementsMet = false;
                            break;
                        }
                    }
                }

                bool isUnlocked = allowDevUnlockAll ||
                                  isDefault ||
                                  isUndeployedZeroReq ||
                                  (isPendingServerUpgrade
                                      ? allLocalRequirementsMet
                                      : snapshotItem.IsUnlocked);
                bool isSelected = string.Equals(serverSelectedId, worldId, StringComparison.Ordinal);
                bool canBypassOfflineForLocal = preferLocalAppliedSelection && !hasLocalRequirements &&
                                                state != WorldCustomizationLobbyPresentationState.ContentMismatch &&
                                                state != WorldCustomizationLobbyPresentationState.UpdateRequired;
                bool canBypassDevUnlock = allowDevUnlockAll &&
                                          !isBusy &&
                                          state != WorldCustomizationLobbyPresentationState.ContentMismatch &&
                                          state != WorldCustomizationLobbyPresentationState.UpdateRequired;
                bool itemActionable = isSystemActionable ||
                                      canBypassOfflineForLocal ||
                                      canBypassDevUnlock ||
                                      ((isUndeployedZeroReq || isLocalSelectionUndeployed) && isLocalZeroReqActionable);

                bool canSelect = isUnlocked && !isSelected && itemActionable;

                var itemData = new WorldCustomizationCarouselItemViewData(
                    worldId,
                    def.DisplayName,
                    def.PreviewImage,
                    isUnlocked,
                    isSelected,
                    canSelect,
                    requirementRowData);

                carouselItems.Add(itemData);
            }

            int count = carouselItems.Count;
            int clampedIndex = count > 0 ? Math.Max(0, Math.Min(requestedIndex, count - 1)) : 0;
            var currentItem = count > 0 ? carouselItems[clampedIndex] : null;

            bool canNavigate = count > 1 && !isBusy &&
                               state != WorldCustomizationLobbyPresentationState.ContentMismatch &&
                               state != WorldCustomizationLobbyPresentationState.UpdateRequired;

            bool canClose = !isBusy;

            return new WorldCustomizationLobbyViewData(
                state,
                clampedIndex,
                count,
                currentItem,
                canNavigate,
                canClose,
                isBusy,
                errorMessage);
        }

        private static bool CheckUpdateRequired(
            WorldCatalogSO catalog,
            WorldCustomizationSnapshot snapshot,
            bool hasAuthSnapshot)
        {
            if (!hasAuthSnapshot) return false;

            // Check if server selected world is unknown to local catalog
            if (!string.IsNullOrEmpty(snapshot.SelectedWorldId) &&
                !catalog.TryGetWorld(snapshot.SelectedWorldId, out _))
            {
                return true;
            }

            // Check if any server item requires higher client content version
            if (snapshot.Worlds != null)
            {
                for (int i = 0; i < snapshot.Worlds.Count; i++)
                {
                    var item = snapshot.Worlds[i];
                    if (catalog.TryGetWorld(item.WorldId, out _) &&
                        item.MinimumClientContentVersion > catalog.ClientContentVersion)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool CheckContentMismatch(
            WorldCatalogSO catalog,
            WorldCustomizationSnapshot snapshot,
            bool hasAuthSnapshot)
        {
            if (!hasAuthSnapshot || snapshot.Worlds == null) return false;

            // For all definitions in local catalog that exist on server, requirement count & IDs must match
            for (int i = 0; i < catalog.Worlds.Count; i++)
            {
                var def = catalog.Worlds[i];
                if (def == null) continue;

                WorldCustomizationSnapshotItem snapshotItem = null;
                for (int j = 0; j < snapshot.Worlds.Count; j++)
                {
                    if (string.Equals(snapshot.Worlds[j].WorldId, def.Id, StringComparison.Ordinal))
                    {
                        snapshotItem = snapshot.Worlds[j];
                        break;
                    }
                }

                if (snapshotItem == null) continue;
                if (def.MinimumClientContentVersion > snapshotItem.MinimumClientContentVersion) continue;

                int localReqCount = def.Requirements != null ? def.Requirements.Count : 0;
                int serverReqCount = snapshotItem.Requirements != null ? snapshotItem.Requirements.Count : 0;

                if (localReqCount != serverReqCount)
                {
                    return true;
                }

                if (def.Requirements != null && snapshotItem.Requirements != null)
                {
                    for (int r = 0; r < def.Requirements.Count; r++)
                    {
                        var localReq = def.Requirements[r];
                        if (localReq == null) continue;

                        bool matched = false;
                        for (int sr = 0; sr < snapshotItem.Requirements.Count; sr++)
                        {
                            if (string.Equals(snapshotItem.Requirements[sr].RequirementId, localReq.RequirementId, StringComparison.Ordinal))
                            {
                                matched = true;
                                break;
                            }
                        }

                        if (!matched)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static IReadOnlyList<WorldCustomizationRequirementRowViewData> BuildRequirementRowData(
            WorldDefinition def,
            WorldCustomizationSnapshotItem snapshotItem,
            bool isPendingServerUpgrade,
            PlayerStats fallbackLifetimeStats)
        {
            if (def.Requirements == null || def.Requirements.Count == 0)
            {
                return Array.Empty<WorldCustomizationRequirementRowViewData>();
            }

            var rows = new List<WorldCustomizationRequirementRowViewData>(def.Requirements.Count);
            for (int i = 0; i < def.Requirements.Count; i++)
            {
                var reqSO = def.Requirements[i];
                if (reqSO == null) continue;

                WorldCustomizationSnapshotRequirementItem serverReq = null;
                if (!isPendingServerUpgrade && snapshotItem != null && snapshotItem.Requirements != null)
                {
                    for (int j = 0; j < snapshotItem.Requirements.Count; j++)
                    {
                        if (string.Equals(snapshotItem.Requirements[j].RequirementId, reqSO.RequirementId, StringComparison.Ordinal))
                        {
                            serverReq = snapshotItem.Requirements[j];
                            break;
                        }
                    }
                }

                long currentValue = 0;
                if (serverReq != null)
                {
                    currentValue = serverReq.CurrentValue;
                }
                else if (WorldLocalProgressEvaluator.TryGetProgressValue(fallbackLifetimeStats, reqSO.ProgressSourceId, out long localValue))
                {
                    currentValue = localValue;
                }

                long targetValue = serverReq != null ? serverReq.TargetValue : reqSO.TargetValue;
                bool isCompleted = serverReq != null ? serverReq.IsCompleted : (targetValue > 0 && currentValue >= targetValue);

                string formattedDesc;
                try
                {
                    formattedDesc = string.IsNullOrEmpty(reqSO.TitleTemplate)
                        ? reqSO.RequirementId
                        : (reqSO.TitleTemplate.Contains("{0")
                            ? string.Format(CultureInfo.InvariantCulture, reqSO.TitleTemplate, targetValue)
                            : reqSO.TitleTemplate);
                }
                catch
                {
                    formattedDesc = reqSO.TitleTemplate ?? reqSO.RequirementId;
                }

                rows.Add(new WorldCustomizationRequirementRowViewData(
                    reqSO.RequirementId,
                    formattedDesc,
                    currentValue,
                    targetValue,
                    isCompleted));
            }

            return rows;
        }

        private static bool IsZeroRequirementCatalogWorld(WorldCatalogSO catalog, string worldId)
        {
            if (catalog == null || string.IsNullOrEmpty(worldId) || !catalog.TryGetWorld(worldId, out var def) || def == null)
            {
                return false;
            }

            bool isDefault = string.Equals(catalog.DefaultWorldId, def.Id, StringComparison.Ordinal) ||
                             string.Equals(def.Id, "default", StringComparison.Ordinal);
            return isDefault || def.Requirements == null || def.Requirements.Count == 0;
        }
    }
}
