using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Content;
using BlockBlast.Features.WorldCustomization.Domain;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationContentCatalogTest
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

        [Test]
        public void ValidateCatalog_ValidDefaultOnly_ReturnsTrue()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def = CreateSO<WorldCustomizationDefinitionSO>();
            def.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            catalog.SetData(1, "default", new[] { def });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsTrue(isValid, $"Expected valid catalog but got error: {error}");
            Assert.IsNull(error);
        }

        [Test]
        public void ValidateCatalog_MissingDefaultWorld_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def = CreateSO<WorldCustomizationDefinitionSO>();
            def.SetData("nature", "Nature", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            catalog.SetData(1, "default", new[] { def });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("Default world 'default' is not found", error);
        }

        [Test]
        public void ValidateCatalog_DefaultWorldHasRequirements_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def = CreateSO<WorldCustomizationDefinitionSO>();
            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_score", "Score {0}", WorldProgressSourceIds.BestScore, 500);
            def.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1, new[] { req });

            catalog.SetData(1, "default", new[] { def });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("must have zero requirements", error);
        }

        [Test]
        public void ValidateCatalog_InvalidWorldIdRegex_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def = CreateSO<WorldCustomizationDefinitionSO>();
            def.SetData("INVALID_UPPERCASE", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            catalog.SetData(1, "INVALID_UPPERCASE", new[] { def });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("invalid", error);
        }

        [Test]
        public void ValidateCatalog_DuplicateWorldId_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def1 = CreateSO<WorldCustomizationDefinitionSO>();
            def1.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            var def2 = CreateSO<WorldCustomizationDefinitionSO>();
            def2.SetData("default", "Duplicate", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            catalog.SetData(1, "default", new[] { def1, def2 });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("Duplicate WorldId", error);
        }

        [Test]
        public void ValidateCatalog_UnsupportedProgressSource_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var defaultDef = CreateSO<WorldCustomizationDefinitionSO>();
            defaultDef.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            var otherDef = CreateSO<WorldCustomizationDefinitionSO>();
            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_unknown", "Unknown {0}", "player.unknown_metric", 100);
            otherDef.SetData("desert", "Desert", _dummySprite, isVisible: true, minimumClientContentVersion: 1, new[] { req });

            catalog.SetData(1, "default", new[] { defaultDef, otherDef });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("unsupported ProgressSourceId", error);
        }

        [Test]
        public void ValidateCatalog_TargetValueZeroOrNegative_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var defaultDef = CreateSO<WorldCustomizationDefinitionSO>();
            defaultDef.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            var otherDef = CreateSO<WorldCustomizationDefinitionSO>();
            var req = CreateSO<WorldUnlockRequirementSO>();
            req.SetData("req_zero", "Zero {0}", WorldProgressSourceIds.BestScore, 0);
            otherDef.SetData("desert", "Desert", _dummySprite, isVisible: true, minimumClientContentVersion: 1, new[] { req });

            catalog.SetData(1, "default", new[] { defaultDef, otherDef });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("Must be > 0", error);
        }

        [Test]
        public void ValidateCatalog_DuplicateRequirementIdAcrossCatalog_ReturnsFalse()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var defaultDef = CreateSO<WorldCustomizationDefinitionSO>();
            defaultDef.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            var worldA = CreateSO<WorldCustomizationDefinitionSO>();
            var reqA = CreateSO<WorldUnlockRequirementSO>();
            reqA.SetData("shared_req_id", "Score {0}", WorldProgressSourceIds.BestScore, 100);
            worldA.SetData("world_a", "World A", _dummySprite, isVisible: true, minimumClientContentVersion: 1, new[] { reqA });

            var worldB = CreateSO<WorldCustomizationDefinitionSO>();
            var reqB = CreateSO<WorldUnlockRequirementSO>();
            reqB.SetData("shared_req_id", "Score {0}", WorldProgressSourceIds.BestScore, 200);
            worldB.SetData("world_b", "World B", _dummySprite, isVisible: true, minimumClientContentVersion: 1, new[] { reqB });

            catalog.SetData(1, "default", new[] { defaultDef, worldA, worldB });

            bool isValid = catalog.ValidateCatalog(out string error);
            Assert.IsFalse(isValid);
            StringAssert.Contains("Duplicate RequirementId", error);
        }

        [Test]
        public void TryGetWorld_ReturnsExpectedDefinition()
        {
            var catalog = CreateSO<WorldCustomizationCatalogSO>();
            var def = CreateSO<WorldCustomizationDefinitionSO>();
            def.SetData("default", "Classic", _dummySprite, isVisible: true, minimumClientContentVersion: 1);

            catalog.SetData(1, "default", new[] { def });

            Assert.IsTrue(catalog.TryGetWorld("default", out var foundDef));
            Assert.AreEqual(def, foundDef);

            Assert.IsTrue(catalog.TryGetWorld("DEFAULT", out var foundUpperDef));
            Assert.AreEqual(def, foundUpperDef);

            Assert.IsFalse(catalog.TryGetWorld("non_existing", out var notFound));
            Assert.IsNull(notFound);
        }
    }
}
