using System;
using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public static class WorldCustomizationStateValidator
{
    public static bool Validate(StoredWorldCustomizationState? state, out string? errorCode)
    {
        if (state == null)
        {
            errorCode = WorldCustomizationErrors.WorldStateCorrupt;
            return false;
        }

        if (state.StateSchemaVersion > WorldCustomizationConstants.CurrentStateSchemaVersion)
        {
            errorCode = WorldCustomizationErrors.WorldStateSchemaUnsupported;
            return false;
        }

        if (state.StateSchemaVersion < 1)
        {
            errorCode = WorldCustomizationErrors.WorldStateCorrupt;
            return false;
        }

        if (state.Revision < 1 ||
            state.CreatedAtUnixSeconds <= 0 ||
            state.UpdatedAtUnixSeconds < state.CreatedAtUnixSeconds ||
            string.IsNullOrWhiteSpace(state.SelectedWorldId) ||
            state.UnlockedWorlds == null)
        {
            errorCode = WorldCustomizationErrors.WorldStateCorrupt;
            return false;
        }

        bool hasDefault = false;
        var seenWorlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < state.UnlockedWorlds.Count; i++)
        {
            var record = state.UnlockedWorlds[i];
            if (record == null || string.IsNullOrWhiteSpace(record.WorldId) || record.UnlockedAtUnixSeconds <= 0)
            {
                errorCode = WorldCustomizationErrors.WorldStateCorrupt;
                return false;
            }

            if (!seenWorlds.Add(record.WorldId))
            {
                errorCode = WorldCustomizationErrors.WorldStateCorrupt;
                return false;
            }

            if (string.Equals(record.WorldId, "default", StringComparison.OrdinalIgnoreCase))
            {
                hasDefault = true;
            }
        }

        if (!hasDefault)
        {
            errorCode = WorldCustomizationErrors.WorldStateCorrupt;
            return false;
        }

        errorCode = null;
        return true;
    }
}
