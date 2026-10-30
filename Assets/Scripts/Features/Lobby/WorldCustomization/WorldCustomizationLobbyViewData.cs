using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    public enum WorldCustomizationLobbyPresentationState
    {
        Empty,
        CachedSyncing,
        Ready,
        OfflineCached,
        ErrorNoCache,
        FeatureUnavailable,
        UpdateRequired,
        ContentMismatch,
        Selecting,
        ApplyingLocalWorld,
        LocalApplyFailed
    }

    public sealed class WorldCustomizationRequirementRowViewData
    {
        public string RequirementId { get; }
        public string Description { get; }
        public long CurrentValue { get; }
        public long TargetValue { get; }
        public bool IsCompleted { get; }

        public WorldCustomizationRequirementRowViewData(
            string requirementId,
            string description,
            long currentValue,
            long targetValue,
            bool isCompleted)
        {
            RequirementId = requirementId ?? string.Empty;
            Description = description ?? string.Empty;
            CurrentValue = currentValue;
            TargetValue = targetValue;
            IsCompleted = isCompleted;
        }
    }

    public sealed class WorldCustomizationCarouselItemViewData
    {
        public string WorldId { get; }
        public string DisplayName { get; }
        public Sprite PreviewSprite { get; }
        public bool IsUnlocked { get; }
        public bool IsSelected { get; }
        public bool CanSelect { get; }
        public bool CanUnselect { get; }
        public bool ShowDimmer => !IsUnlocked;
        public IReadOnlyList<WorldCustomizationRequirementRowViewData> Requirements { get; }

        public WorldCustomizationCarouselItemViewData(
            string worldId,
            string displayName,
            Sprite previewSprite,
            bool isUnlocked,
            bool isSelected,
            bool canSelect,
            bool canUnselect,
            IReadOnlyList<WorldCustomizationRequirementRowViewData> requirements)
        {
            WorldId = worldId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            PreviewSprite = previewSprite;
            IsUnlocked = isUnlocked;
            IsSelected = isSelected;
            CanSelect = canSelect;
            CanUnselect = canUnselect;
            Requirements = requirements ?? Array.Empty<WorldCustomizationRequirementRowViewData>();
        }
    }

    public sealed class WorldCustomizationLobbyViewData
    {
        public WorldCustomizationLobbyPresentationState State { get; }
        public int CurrentIndex { get; }
        public int TotalCount { get; }
        public bool HasPrevious => CurrentIndex > 0;
        public bool HasNext => CurrentIndex < TotalCount - 1;
        public WorldCustomizationCarouselItemViewData CurrentItem { get; }
        public bool CanNavigate { get; }
        public bool CanClose { get; }
        public bool IsBusy { get; }
        public string ErrorMessage { get; }

        public WorldCustomizationLobbyViewData(
            WorldCustomizationLobbyPresentationState state,
            int currentIndex,
            int totalCount,
            WorldCustomizationCarouselItemViewData currentItem,
            bool canNavigate,
            bool canClose,
            bool isBusy,
            string errorMessage = null)
        {
            State = state;
            CurrentIndex = currentIndex;
            TotalCount = totalCount;
            CurrentItem = currentItem;
            CanNavigate = canNavigate;
            CanClose = canClose;
            IsBusy = isBusy;
            ErrorMessage = errorMessage;
        }
    }
}
