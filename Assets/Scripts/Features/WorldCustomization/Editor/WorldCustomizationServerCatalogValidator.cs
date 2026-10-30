#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Content;

namespace BlockBlast.Features.WorldCustomization.Editor
{
    public static class WorldCustomizationServerCatalogValidator
    {
        public static bool ValidateExport(
            WorldCustomizationCatalogSO catalogSO,
            WorldCustomizationFinalContentExport contentExport,
            WorldCustomizationRolloutExportDto rolloutExport,
            out string error)
        {
            if (catalogSO == null)
            {
                error = "Catalog ScriptableObject is null.";
                return false;
            }

            if (!catalogSO.ValidateCatalog(out error))
            {
                return false;
            }

            if (contentExport == null)
            {
                error = "Content export document is null.";
                return false;
            }

            if (rolloutExport == null)
            {
                error = "Rollout export document is null.";
                return false;
            }

            if (contentExport.ExportSchemaVersion != 1)
            {
                error = $"Content ExportSchemaVersion must be 1, got {contentExport.ExportSchemaVersion}.";
                return false;
            }

            if (rolloutExport.ExportSchemaVersion != 1)
            {
                error = $"Rollout ExportSchemaVersion must be 1, got {rolloutExport.ExportSchemaVersion}.";
                return false;
            }

            if (contentExport.ClientContentVersion < 1)
            {
                error = $"Content ClientContentVersion must be >= 1, got {contentExport.ClientContentVersion}.";
                return false;
            }

            if (rolloutExport.ServerCatalogVersion < 1)
            {
                error = $"Rollout ServerCatalogVersion must be >= 1, got {rolloutExport.ServerCatalogVersion}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(contentExport.ContentHash))
            {
                error = "ContentHash is missing or empty.";
                return false;
            }

            if (!string.Equals(contentExport.ContentHash, rolloutExport.ExpectedContentHash, StringComparison.OrdinalIgnoreCase))
            {
                error = $"ContentHash mismatch. Content: '{contentExport.ContentHash}', Rollout expected: '{rolloutExport.ExpectedContentHash}'.";
                return false;
            }

            var contentWorlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < contentExport.Worlds.Count; i++)
            {
                contentWorlds.Add(contentExport.Worlds[i].WorldId);
            }

            var rolloutWorlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool defaultIsActive = false;
            for (int i = 0; i < rolloutExport.Worlds.Count; i++)
            {
                var rWorld = rolloutExport.Worlds[i];
                rolloutWorlds.Add(rWorld.WorldId);
                if (string.Equals(rWorld.WorldId, catalogSO.DefaultWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    defaultIsActive = rWorld.IsActive;
                }
            }

            if (!defaultIsActive)
            {
                error = $"Default world '{catalogSO.DefaultWorldId}' must be active in rollout.";
                return false;
            }

            foreach (var worldId in contentWorlds)
            {
                if (!rolloutWorlds.Contains(worldId))
                {
                    error = $"World '{worldId}' exists in content export but is missing in rollout manifest.";
                    return false;
                }
            }

            foreach (var worldId in rolloutWorlds)
            {
                if (!contentWorlds.Contains(worldId))
                {
                    error = $"World '{worldId}' exists in rollout manifest but is missing in content export.";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
#endif
