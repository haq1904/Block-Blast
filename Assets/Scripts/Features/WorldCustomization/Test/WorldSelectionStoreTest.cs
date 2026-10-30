using NUnit.Framework;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldSelectionStoreTest
    {
        private SessionWorldSelectionStore _selectionStore;

        [SetUp]
        public void SetUp()
        {
            _selectionStore = new SessionWorldSelectionStore();
        }

        [Test]
        public void GetSelectedWorldId_WhenEmpty_ReturnsDefaultWorldId()
        {
            string selected = _selectionStore.GetSelectedWorldId("default");
            Assert.AreEqual("default", selected);
        }

        [Test]
        public void SaveSelectedWorldId_HoldsInMemory_AndLoadsSameValue()
        {
            _selectionStore.SaveSelectedWorldId("world_desert");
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

            Assert.AreEqual("default", freshSession.GetSelectedWorldId("default"));
        }
    }
}
