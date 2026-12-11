using System.Collections.Generic;
using System.IO;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Content;
using BlockBlast.Features.WorldCustomization.Domain;
using BlockBlast.Features.WorldCustomization.Editor;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationServerCatalogExporterTest
    {
        private List<ScriptableObject> _createdObjects;
        private Sprite _dummySprite;
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<ScriptableObject>();
            var texture = new Texture2D(2, 2);
            _dummySprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
            _tempDir = Path.Combine(Application.temporaryCachePath, "WorldCustomizationExporterTest_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            if (_dummySprite != null)
            {
                if (_dummySprite.texture != null)
                {
                    Object.DestroyImmediate(_dummySprite.texture);
                }
                Object.DestroyImmediate(_dummySprite);
            }

            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        private T CreateSO<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(so);
            return so;
        }

        [Test]
        public void BuildExports_IsDeterministic_ProducesIdenticalHashAndBytes()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = new WorldDefinition("default", "Classic", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1);
            catalog.SetData(1, "default", new[] { def });

            var (json1, export1, rollout1) = WorldCustomizationServerCatalogExporter.BuildExports(catalog, 1);
            var (json2, export2, rollout2) = WorldCustomizationServerCatalogExporter.BuildExports(catalog, 1);

            Assert.AreEqual(export1.ContentHash, export2.ContentHash);
            Assert.AreEqual(json1, json2);
            Assert.AreEqual(rollout1.ExpectedContentHash, export1.ContentHash);
            Assert.AreEqual("539a265e8ab072caf2499a992a78547e9e0a83b8293fd7be7e529ad82d13ddc6", export1.ContentHash);
        }

        [Test]
        public void Export_ToTempDirectory_WritesValidFiles()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = new WorldDefinition("default", "Classic", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1);
            catalog.SetData(1, "default", new[] { def });

            string contentPath = Path.Combine(_tempDir, "content.json");
            string rolloutPath = Path.Combine(_tempDir, "rollout.json");

            bool success = WorldCustomizationServerCatalogExporter.Export(catalog, contentPath, rolloutPath, 1, out string error);
            Assert.IsTrue(success, $"Export failed: {error}");
            Assert.IsTrue(File.Exists(contentPath));
            Assert.IsTrue(File.Exists(rolloutPath));

            string contentText = File.ReadAllText(contentPath);
            StringAssert.Contains("\"worldId\": \"default\"", contentText);
            StringAssert.Contains("\"contentHash\": \"539a265e8ab072caf2499a992a78547e9e0a83b8293fd7be7e529ad82d13ddc6\"", contentText);
        }

        [Test]
        public void BuildExports_SortsWorldsAndRequirementsOrdinally()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var reqZ = CreateSO<WorldUnlockRequirementSO>();
            reqZ.SetData("z_req", "Z {0}", WorldProgressSourceIds.BestScore, 20);
            var reqA = CreateSO<WorldUnlockRequirementSO>();
            reqA.SetData("a_req", "A {0}", WorldProgressSourceIds.BestScore, 10);
            var defB = new WorldDefinition("beta_world", "Beta", _dummySprite, "Assets/Scenes/WorldContent/World_Beta.unity", 1, new[] { reqZ, reqA });

            var defDefault = new WorldDefinition("default", "Classic", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1);

            catalog.SetData(1, "default", new[] { defB, defDefault });

            var (_, finalExport, _) = WorldCustomizationServerCatalogExporter.BuildExports(catalog, 1);

            // Worlds sorted: "beta_world", "default"
            Assert.AreEqual("beta_world", finalExport.Worlds[0].WorldId);
            Assert.AreEqual("default", finalExport.Worlds[1].WorldId);

            // Requirements sorted: "a_req", "z_req"
            Assert.AreEqual("a_req", finalExport.Worlds[0].Requirements[0].RequirementId);
            Assert.AreEqual("z_req", finalExport.Worlds[0].Requirements[1].RequirementId);
        }

        [Test]
        public void Export_FromProjectWorldCatalogAsset_MatchesBaselineJsonByteForByte()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldCatalogSO>("Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset");
            Assert.IsNotNull(catalog, "Could not load WorldCatalog.asset");
            Assert.AreEqual(3, catalog.ClientContentVersion);

            var (contentJson, finalExport, rolloutExport) = WorldCustomizationServerCatalogExporter.BuildExports(catalog, 3, true);

            Assert.IsFalse(string.IsNullOrWhiteSpace(finalExport.ContentHash));
            Assert.AreEqual(finalExport.ContentHash, rolloutExport.ExpectedContentHash);
            Assert.AreEqual(3, rolloutExport.ServerCatalogVersion);
            Assert.AreEqual(6, finalExport.Worlds.Count);
            Assert.AreEqual(6, rolloutExport.Worlds.Count);

            int totalRequirements = 0;
            for (int i = 0; i < finalExport.Worlds.Count; i++)
            {
                totalRequirements += finalExport.Worlds[i].Requirements.Count;
                Assert.IsTrue(rolloutExport.Worlds[i].IsActive);
            }
            Assert.AreEqual(34, totalRequirements);

            string expectedContent = File.ReadAllText(WorldCustomizationServerCatalogExporter.DefaultContentPath).Replace("\r\n", "\n");
            Assert.AreEqual(expectedContent, contentJson.Replace("\r\n", "\n"));
        }
    }
}
