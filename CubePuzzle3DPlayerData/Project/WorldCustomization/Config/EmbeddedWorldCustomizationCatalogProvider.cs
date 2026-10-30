using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace CubePuzzle3DPlayerData.WorldCustomization.Config;

public sealed class EmbeddedWorldCustomizationCatalogProvider : IWorldCustomizationCatalogProvider
{
    private const string ContentLogicalName = "CubePuzzle3DPlayerData.WorldCustomization.ContentCatalogV1";
    private const string RolloutLogicalName = "CubePuzzle3DPlayerData.WorldCustomization.RolloutCatalogV1";

    private readonly Lazy<WorldCustomizationServerCatalog> _catalogLazy;

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public EmbeddedWorldCustomizationCatalogProvider()
        : this(typeof(EmbeddedWorldCustomizationCatalogProvider).Assembly)
    {
    }

    public EmbeddedWorldCustomizationCatalogProvider(Assembly assembly)
    {
        _catalogLazy = new Lazy<WorldCustomizationServerCatalog>(() => LoadAndMergeCatalog(assembly));
    }

    public WorldCustomizationServerCatalog GetCatalog()
    {
        return _catalogLazy.Value;
    }

    private static WorldCustomizationServerCatalog LoadAndMergeCatalog(Assembly assembly)
    {
        using var contentStream = assembly.GetManifestResourceStream(ContentLogicalName)
            ?? throw new InvalidOperationException($"Embedded resource '{ContentLogicalName}' not found in assembly '{assembly.FullName}'.");

        using var contentReader = new StreamReader(contentStream);
        string contentJson = contentReader.ReadToEnd();
        var contentDoc = JsonSerializer.Deserialize<WorldCustomizationContentDocument>(contentJson, s_jsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize content document.");

        using var rolloutStream = assembly.GetManifestResourceStream(RolloutLogicalName)
            ?? throw new InvalidOperationException($"Embedded resource '{RolloutLogicalName}' not found in assembly '{assembly.FullName}'.");

        using var rolloutReader = new StreamReader(rolloutStream);
        string rolloutJson = rolloutReader.ReadToEnd();
        var rolloutDoc = JsonSerializer.Deserialize<WorldCustomizationRolloutDocument>(rolloutJson, s_jsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize rollout document.");

        if (contentDoc.ExportSchemaVersion != 1)
        {
            throw new InvalidOperationException($"Unsupported content ExportSchemaVersion {contentDoc.ExportSchemaVersion}.");
        }

        if (rolloutDoc.ExportSchemaVersion != 1)
        {
            throw new InvalidOperationException($"Unsupported rollout ExportSchemaVersion {rolloutDoc.ExportSchemaVersion}.");
        }

        if (!string.Equals(contentDoc.ContentHash, rolloutDoc.ExpectedContentHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"ContentHash mismatch: Content={contentDoc.ContentHash}, Rollout={rolloutDoc.ExpectedContentHash}.");
        }

        var rolloutMap = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rolloutDoc.Worlds.Count; i++)
        {
            var rw = rolloutDoc.Worlds[i];
            rolloutMap[rw.WorldId] = rw.IsActive;
        }

        var mergedWorlds = new Dictionary<string, WorldCustomizationServerDefinition>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < contentDoc.Worlds.Count; i++)
        {
            var cw = contentDoc.Worlds[i];
            if (!rolloutMap.TryGetValue(cw.WorldId, out bool isActive))
            {
                throw new InvalidOperationException($"World '{cw.WorldId}' is missing from rollout document.");
            }

            var requirements = new List<WorldCustomizationServerRequirement>();
            if (cw.Requirements != null)
            {
                for (int r = 0; r < cw.Requirements.Count; r++)
                {
                    var req = cw.Requirements[r];
                    requirements.Add(new WorldCustomizationServerRequirement(
                        req.RequirementId,
                        req.ProgressSourceId,
                        req.TargetValue));
                }
            }

            mergedWorlds[cw.WorldId] = new WorldCustomizationServerDefinition(
                cw.WorldId,
                cw.MinimumClientContentVersion,
                isActive,
                requirements);
        }

        if (!mergedWorlds.ContainsKey("default") || !mergedWorlds["default"].IsActive)
        {
            throw new InvalidOperationException("Default world 'default' must exist and be active.");
        }

        return new WorldCustomizationServerCatalog(
            rolloutDoc.ServerCatalogVersion,
            contentDoc.ClientContentVersion,
            contentDoc.ContentHash,
            mergedWorlds);
    }
}
