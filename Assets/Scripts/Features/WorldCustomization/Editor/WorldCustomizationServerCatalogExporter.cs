#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Content;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Editor
{
    public static class WorldCustomizationServerCatalogExporter
    {
        public const string DefaultContentPath = "CubePuzzle3DPlayerData/Project/WorldCustomization/Config/world_customization_content_export_v1.json";
        public const string DefaultRolloutPath = "CubePuzzle3DPlayerData/Project/WorldCustomization/Config/world_customization_rollout_v1.json";
        public const string DefaultCatalogSOPath = "Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset";

        [MenuItem("BlockBlast/World Customization/Export Server Catalog")]
        public static void ExportFromMenu()
        {
            var catalogSO = AssetDatabase.LoadAssetAtPath<WorldCatalogSO>(DefaultCatalogSOPath);
            if (catalogSO == null)
            {
                Debug.LogError($"[WorldCustomizationServerCatalogExporter] Could not find catalog SO at '{DefaultCatalogSOPath}'.");
                return;
            }

            if (!Export(catalogSO, DefaultContentPath, DefaultRolloutPath, catalogSO.ClientContentVersion, out string error, activateAllWorlds: true))
            {
                Debug.LogError($"[WorldCustomizationServerCatalogExporter] Export failed: {error}");
                return;
            }

            Debug.Log("[WorldCustomizationServerCatalogExporter] Successfully exported server catalog and rollout documents.");
        }

        public static bool Export(
            WorldCatalogSO catalogSO,
            string contentPath,
            string rolloutPath,
            int serverCatalogVersion,
            out string error,
            bool activateAllWorlds = true)
        {
            if (catalogSO == null)
            {
                error = "Catalog SO is null.";
                return false;
            }

            if (!catalogSO.ValidateCatalog(out error))
            {
                return false;
            }

            var (contentJson, finalContentExport, rolloutExport) = BuildExports(catalogSO, serverCatalogVersion, activateAllWorlds);

            if (!WorldCustomizationServerCatalogValidator.ValidateExport(catalogSO, finalContentExport, rolloutExport, out error))
            {
                return false;
            }

            string rolloutJson = SerializeJson(rolloutExport);

            // Write atomically to contentPath
            if (!AtomicWrite(contentPath, contentJson, out error))
            {
                return false;
            }

            // Write atomically to rolloutPath
            if (!AtomicWrite(rolloutPath, rolloutJson, out error))
            {
                return false;
            }

            error = null;
            return true;
        }

        public static (string contentJson, WorldCustomizationFinalContentExport finalExport, WorldCustomizationRolloutExportDto rolloutExport)
            BuildExports(WorldCatalogSO catalogSO, int serverCatalogVersion = 1, bool activateAllWorlds = true)
        {
            var payload = new WorldCustomizationContentExportPayload
            {
                ExportSchemaVersion = 1,
                ClientContentVersion = catalogSO.ClientContentVersion,
                Worlds = new List<WorldContentExportItemDto>()
            };

            for (int i = 0; i < catalogSO.Worlds.Count; i++)
            {
                var def = catalogSO.Worlds[i];
                var worldDto = new WorldContentExportItemDto
                {
                    WorldId = def.Id,
                    MinimumClientContentVersion = def.MinimumClientContentVersion,
                    Requirements = new List<WorldRequirementExportItemDto>()
                };

                if (def.Requirements != null)
                {
                    for (int r = 0; r < def.Requirements.Count; r++)
                    {
                        var req = def.Requirements[r];
                        worldDto.Requirements.Add(new WorldRequirementExportItemDto
                        {
                            RequirementId = req.RequirementId,
                            ProgressSourceId = req.ProgressSourceId,
                            TargetValue = req.TargetValue
                        });
                    }

                    // Sort requirements ordinally by RequirementId
                    worldDto.Requirements.Sort((a, b) => string.Compare(a.RequirementId, b.RequirementId, StringComparison.Ordinal));
                }

                payload.Worlds.Add(worldDto);
            }

            // Sort worlds ordinally by WorldId
            payload.Worlds.Sort((a, b) => string.Compare(a.WorldId, b.WorldId, StringComparison.Ordinal));

            // Compute hash on canonical payload excluding contentHash
            string payloadJson = SerializeJson(payload);
            string contentHash = ComputeSha256Hex(payloadJson);

            var finalContentExport = new WorldCustomizationFinalContentExport
            {
                ExportSchemaVersion = payload.ExportSchemaVersion,
                ClientContentVersion = payload.ClientContentVersion,
                ContentHash = contentHash,
                Worlds = payload.Worlds
            };

            string finalContentJson = SerializeJson(finalContentExport);

            // Build rollout export
            var rolloutWorlds = new List<WorldRolloutExportItemDto>();
            for (int i = 0; i < payload.Worlds.Count; i++)
            {
                string worldId = payload.Worlds[i].WorldId;
                bool isActive = activateAllWorlds || string.Equals(worldId, catalogSO.DefaultWorldId, StringComparison.OrdinalIgnoreCase);
                rolloutWorlds.Add(new WorldRolloutExportItemDto
                {
                    WorldId = worldId,
                    IsActive = isActive
                });
            }

            rolloutWorlds.Sort((a, b) => string.Compare(a.WorldId, b.WorldId, StringComparison.Ordinal));

            var rolloutExport = new WorldCustomizationRolloutExportDto
            {
                ExportSchemaVersion = 1,
                ServerCatalogVersion = serverCatalogVersion,
                ExpectedContentHash = contentHash,
                Worlds = rolloutWorlds
            };

            return (finalContentJson, finalContentExport, rolloutExport);
        }

        public static string ComputeSha256Hex(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            using var sha256 = SHA256.Create();
            byte[] hash = sha256.ComputeHash(bytes);
            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static string SerializeJson(object obj)
        {
            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Include,
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver()
            };
            // Normalize CRLF to LF for deterministic hash across platforms
            string json = JsonConvert.SerializeObject(obj, settings);
            return json.Replace("\r\n", "\n") + "\n";
        }

        private static bool AtomicWrite(string destinationPath, string content, out string error)
        {
            try
            {
                string dir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempFile = destinationPath + ".tmp." + Guid.NewGuid().ToString("N");
                // Write with UTF-8 without BOM, LF endings
                var utf8NoBom = new UTF8Encoding(false);
                File.WriteAllText(tempFile, content, utf8NoBom);

                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Move(tempFile, destinationPath);

                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to write to '{destinationPath}': {ex.Message}";
                return false;
            }
        }
    }
}
#endif
