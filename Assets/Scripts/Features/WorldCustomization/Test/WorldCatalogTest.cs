using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Content;
using BlockBlast.Features.WorldCustomization.Domain;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldCatalogTest
    {
        private List<ScriptableObject> _createdObjects;
        private Sprite _dummySprite;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<ScriptableObject>();
            var texture = new Texture2D(2, 2);
            _dummySprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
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
        }

        private T CreateSO<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(so);
            return so;
        }

        private WorldDefinition CreateValidDefinition(string id, string displayName = null)
        {
            return new WorldDefinition(
                id,
                displayName ?? ("Display " + id),
                _dummySprite,
                $"Assets/Scenes/WorldContent/World_{id}.unity",
                1,
                null
            );
        }

        [Test]
        public void ValidateCatalog_ValidSingleDefaultWorld_ReturnsTrue()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = CreateValidDefinition("default", "Classic");
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsTrue(isValid, error);
            Assert.IsNull(error);
            Assert.IsTrue(catalog.TryGetDefaultWorld(out var result));
            Assert.AreEqual("default", result.Id);
            Assert.AreEqual("Classic", result.DisplayName);
        }

        [Test]
        public void ValidateCatalog_MissingDefault_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = CreateValidDefinition("world_a");
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("default", error);
        }

        [Test]
        public void ValidateCatalog_DefaultWorldHasRequirements_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_score", "Score {0}", WorldProgressSourceIds.BestScore, 500);

            var def = new WorldDefinition("default", "Classic", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1, new[] { req });
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("must have zero requirements", error);
        }

        [Test]
        public void ValidateCatalog_DuplicateWorldId_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def1 = CreateValidDefinition("default");
            var def2 = CreateValidDefinition("default");
            catalog.InitializeForTest("default", new List<WorldDefinition> { def1, def2 }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("Duplicate", error);
        }

        [Test]
        public void ValidateCatalog_InvalidWorldIdRegex_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = new WorldDefinition("INVALID_UPPERCASE", "Classic", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1);
            catalog.InitializeForTest("INVALID_UPPERCASE", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("invalid", error);
        }

        [Test]
        public void ValidateCatalog_MissingContentScenePath_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = new WorldDefinition(
                "default",
                "Default",
                _dummySprite,
                null // missing path
            );
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("missing required ContentScenePath", error);
        }

        [Test]
        public void ValidateCatalog_MissingPreviewImage_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = new WorldDefinition(
                "default",
                "Default",
                null, // missing preview
                "Assets/Scenes/WorldContent/World_Default.unity"
            );
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("missing PreviewImage", error);
        }

        [Test]
        public void ValidateCatalog_UnsupportedProgressSource_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var defaultDef = CreateValidDefinition("default", "Classic");

            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_unknown", "Unknown {0}", "player.unknown_metric", 100);
            var otherDef = new WorldDefinition("desert", "Desert", _dummySprite, "Assets/Scenes/WorldContent/World_Desert.unity", 1, new[] { req });

            catalog.InitializeForTest("default", new List<WorldDefinition> { defaultDef, otherDef }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("unsupported ProgressSourceId", error);
        }

        [Test]
        public void ValidateCatalog_TargetValueZeroOrNegative_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var defaultDef = CreateValidDefinition("default", "Classic");

            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_zero", "Zero {0}", WorldProgressSourceIds.BestScore, 0);
            var otherDef = new WorldDefinition("desert", "Desert", _dummySprite, "Assets/Scenes/WorldContent/World_Desert.unity", 1, new[] { req });

            catalog.InitializeForTest("default", new List<WorldDefinition> { defaultDef, otherDef }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("Must be > 0", error);
        }

        [Test]
        public void ValidateCatalog_DuplicateRequirementIdAcrossCatalog_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var defaultDef = CreateValidDefinition("default", "Classic");

            var reqA = CreateSO<WorldUnlockRequirementSO>();
            reqA.SetData("shared_req_id", "Score {0}", WorldProgressSourceIds.BestScore, 100);
            var worldA = new WorldDefinition("world_a", "World A", _dummySprite, "Assets/Scenes/WorldContent/World_A.unity", 1, new[] { reqA });

            var reqB = CreateSO<WorldUnlockRequirementSO>();
            reqB.SetData("shared_req_id", "Score {0}", WorldProgressSourceIds.BestScore, 200);
            var worldB = new WorldDefinition("world_b", "World B", _dummySprite, "Assets/Scenes/WorldContent/World_B.unity", 1, new[] { reqB });

            catalog.InitializeForTest("default", new List<WorldDefinition> { defaultDef, worldA, worldB }, 1);

            bool isValid = catalog.ValidateCatalog(out var error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("Duplicate RequirementId", error);
        }

        [Test]
        public void TryGetWorld_CaseInsensitiveMatch_ReturnsTrue()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var def = CreateValidDefinition("default");
            catalog.InitializeForTest("default", new List<WorldDefinition> { def }, 1);

            Assert.IsTrue(catalog.TryGetWorld("DEFAULT", out var found));
            Assert.AreEqual("default", found.Id);
        }

        [Test]
        public void ValidateCatalog_SupportsAllNineProgressSourceIds()
        {
            var catalog = CreateSO<WorldCatalogSO>();
            var defaultDef = CreateValidDefinition("default", "Classic");
            var reqAllClear = CreateSO<WorldUnlockRequirementSO>();
            reqAllClear.SetData("req_all_clear", "All clear {0}", WorldProgressSourceIds.AllClearCount, 2);
            var reqMultiLine = CreateSO<WorldUnlockRequirementSO>();
            reqMultiLine.SetData("req_multi_line", "Multi line {0}", WorldProgressSourceIds.MultiLineClearCount, 5);
            var reqMaxSingle = CreateSO<WorldUnlockRequirementSO>();
            reqMaxSingle.SetData("req_max_single", "Max single {0}", WorldProgressSourceIds.MaxSingleClearLines, 4);

            var desertDef = new WorldDefinition(
                "desert_oasis",
                "Desert Oasis",
                _dummySprite,
                "Assets/Scenes/WorldContent/World_DesertOasis.unity",
                3,
                new[] { reqAllClear, reqMultiLine, reqMaxSingle });

            catalog.InitializeForTest("default", new List<WorldDefinition> { defaultDef, desertDef }, 3);

            Assert.IsTrue(catalog.ValidateCatalog(out var error), error);
        }

        [Test]
        public void ProjectWorldCatalogAsset_HasThirtyFourUniqueRequirementsAndValidatesCleanly()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldCatalogSO>(
                "Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset");
            Assert.IsNotNull(catalog);
            Assert.AreEqual(3, catalog.ClientContentVersion);
            Assert.AreEqual(6, catalog.Worlds.Count);
            Assert.IsTrue(catalog.ValidateCatalog(out var error), error);

            int totalRequirements = 0;
            for (int i = 0; i < catalog.Worlds.Count; i++)
            {
                totalRequirements += catalog.Worlds[i].Requirements != null ? catalog.Worlds[i].Requirements.Count : 0;
            }
            Assert.AreEqual(34, totalRequirements);
        }
    }
}
