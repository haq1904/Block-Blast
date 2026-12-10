using System.Collections.Generic;
using BlockBlast.Core.Persistence;
using NUnit.Framework;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldSelectionStoreTest
    {
        private sealed class FakeKeyValueStore : IKeyValueStore
        {
            private readonly Dictionary<string, string> _strings = new();
            public int SaveCount { get; private set; }

            public bool HasKey(string key) => _strings.ContainsKey(key);
            public int GetInt(string key, int defaultValue = 0) => defaultValue;
            public void SetInt(string key, int value) {}
            public string GetString(string key, string defaultValue = null) => _strings.TryGetValue(key, out string v) ? v : defaultValue;
            public void SetString(string key, string value) => _strings[key] = value;
            public void DeleteKey(string key) => _strings.Remove(key);
            public void Save() => SaveCount++;
        }

        private SessionWorldSelectionStore _selectionStore;

        [SetUp]
        public void SetUp()
        {
            _selectionStore = new SessionWorldSelectionStore();
        }

        [Test]
        public void GetSelectedWorldId_WhenEmpty_ReturnsDefaultWorldId()
        {
            Assert.IsFalse(_selectionStore.HasSavedSelection);
            string selected = _selectionStore.GetSelectedWorldId("default");
            Assert.AreEqual("default", selected);
        }

        [Test]
        public void SaveSelectedWorldId_HoldsInMemory_AndLoadsSameValue()
        {
            _selectionStore.SaveSelectedWorldId("world_desert");
            Assert.IsTrue(_selectionStore.HasSavedSelection);
            string reloaded = _selectionStore.GetSelectedWorldId("default");

            Assert.AreEqual("world_desert", reloaded);
        }

        [Test]
        public void SaveSelectedWorldId_EmptyOrNull_DoesNotOverwrite()
        {
            _selectionStore.SaveSelectedWorldId("world_forest");
            _selectionStore.SaveSelectedWorldId(null);
            _selectionStore.SaveSelectedWorldId("");

            Assert.AreEqual("world_forest", _selectionStore.GetSelectedWorldId("default"));
        }

        [Test]
        public void NewSessionStore_DoesNotRetainPreviousInstanceValue()
        {
            _selectionStore.SaveSelectedWorldId("world_desert");
            var freshSession = new SessionWorldSelectionStore();

            Assert.IsFalse(freshSession.HasSavedSelection);
            Assert.AreEqual("default", freshSession.GetSelectedWorldId("default"));
        }

        [Test]
        public void LocalPrefsStore_PersistsAcrossStoreInstancesAndSupportsClear()
        {
            var kvStore = new FakeKeyValueStore();
            var storeA = new LocalPrefsWorldSelectionStore(kvStore);

            Assert.IsFalse(storeA.HasSavedSelection);
            Assert.AreEqual("default", storeA.GetSelectedWorldId("default"));

            storeA.SaveSelectedWorldId("cloud_garden");
            Assert.IsTrue(storeA.HasSavedSelection);
            Assert.AreEqual(1, kvStore.SaveCount);

            // Simulate full app restart by instantiating a fresh store reading the same KV store
            var storeB = new LocalPrefsWorldSelectionStore(kvStore);
            Assert.IsTrue(storeB.HasSavedSelection);
            Assert.AreEqual("cloud_garden", storeB.GetSelectedWorldId("default"));

            storeB.Clear();
            Assert.IsFalse(storeB.HasSavedSelection);
            Assert.AreEqual("default", storeB.GetSelectedWorldId("default"));
            Assert.AreEqual(2, kvStore.SaveCount);
        }
    }
}
