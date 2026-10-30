#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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
        public const string DefaultCatalogSOPath = "Assets/ScriptableObjects/WorldCustomization/CustomizationCatalog.asset";

        [MenuItem("BlockBlast/World Customization/Export Server Catalog")]
        public static void ExportFromMenu()
        {
            var catalogSO = AssetDatabase.LoadAssetAtPath<WorldCustomizationCatalogSO>(DefaultCatalogSOPath);
            if (catalogSO == null)
            {
                Debug.LogError($"[WorldCustomizationServerCatalogExporter] Could not find catalog SO at '{DefaultCatalogSOPath}'.");
                return;
            }

            if (!Export(catalogSO, DefaultContentPath, DefaultRolloutPath, 1, out string error))
            {
                Debug.LogError($"[WorldCustomizationServerCatalogExporter] Export failed: {error}");
                return;
            }

            Debug.Log("[WorldCustomizationServerCatalogExporter] Successfully exported server catalog and rollout documents.");
        }

        public static bool Export(
            WorldCustomizationCatalogSO catalogSO,
            string contentPath,
            string rolloutPath,
            int serverCatalogVersion,
            out string error)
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

            var (contentJson, finalContentExport, rolloutExport) = BuildExports(catalogSO, serverCatalogVersion);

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
            BuildExports(WorldCustomizationCatalogSO catalogSO, int serverCatalogVersion = 1)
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
                    WorldId = def.WorldId,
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

            // Build matching rollout document
            var rolloutExport = new WorldCustomizationRolloutExportDto
            {
                ExportSchemaVersion = 1,
                ServerCatalogVersion = serverCatalogVersion,
                ExpectedContentHash = contentHash,
                Worlds = new List<WorldRolloutExportItemDto>()
            };

            for (int i = 0; i < payload.Worlds.Count; i++)
            {
                rolloutExport.Worlds.Add(new WorldRolloutExportItemDto
                {
                    WorldId = payload.Worlds[i].WorldId,
                    IsActive = true
                });
            }

            return (finalContentJson, finalContentExport, rolloutExport);
        }

        public static string SerializeJson(object obj)
        {
            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Include
            };

            string json = JsonConvert.SerializeObject(obj, settings);
            return json.Replace("\r\n", "\n") + "\n";
        }

        public static string ComputeSha256Hex(string input)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(bytes);
            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static bool AtomicWrite(string targetPath, string content, out string error)
        {
            try
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tmpPath = targetPath + ".tmp";
                File.WriteAllText(tmpPath, content, new UTF8Encoding(false));

                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }

                File.Move(tmpPath, targetPath);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to write '{targetPath}': {ex.Message}";
                return false;
            }
        }
    }
}
#endif
