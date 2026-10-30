using System;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public sealed class WorldSelectionResult
{
    public SelectWorldStatus Status { get; }
    public string? ErrorCode { get; }
    public bool HasSelectionChanged { get; }

    private WorldSelectionResult(SelectWorldStatus status, string? errorCode, bool hasSelectionChanged)
    {
        Status = status;
        ErrorCode = errorCode;
        HasSelectionChanged = hasSelectionChanged;
    }

    public static WorldSelectionResult Selected() => new(SelectWorldStatus.Selected, null, true);
    public static WorldSelectionResult AlreadySelected() => new(SelectWorldStatus.AlreadySelected, null, false);
    public static WorldSelectionResult Rejected(string errorCode) => new(SelectWorldStatus.Rejected, errorCode, false);
}

public static class WorldSelectionCommand
{
    public static WorldSelectionResult Execute(
        StoredWorldCustomizationState candidate,
        WorldCustomizationServerCatalog catalog,
        string requestedWorldId,
        int clientContentVersion,
        long serverNowUnixSeconds)
    {
        if (!catalog.Worlds.TryGetValue(requestedWorldId, out var def))
        {
            return WorldSelectionResult.Rejected(WorldCustomizationErrors.WorldUnknown);
        }

        if (!def.IsActive)
        {
            return WorldSelectionResult.Rejected(WorldCustomizationErrors.WorldInactive);
        }

        if (clientContentVersion < def.MinimumClientContentVersion)
        {
            return WorldSelectionResult.Rejected(WorldCustomizationErrors.ClientContentOutdated);
        }

        bool isUnlocked = false;
        for (int i = 0; i < candidate.UnlockedWorlds.Count; i++)
        {
            if (string.Equals(candidate.UnlockedWorlds[i].WorldId, requestedWorldId, StringComparison.OrdinalIgnoreCase))
            {
                isUnlocked = true;
                break;
            }
        }

        if (!isUnlocked)
        {
            return WorldSelectionResult.Rejected(WorldCustomizationErrors.WorldLocked);
        }

        if (string.Equals(candidate.SelectedWorldId, requestedWorldId, StringComparison.OrdinalIgnoreCase))
        {
            return WorldSelectionResult.AlreadySelected();
        }

        candidate.SelectedWorldId = def.WorldId;
        candidate.UpdatedAtUnixSeconds = serverNowUnixSeconds;
        return WorldSelectionResult.Selected();
    }
}
