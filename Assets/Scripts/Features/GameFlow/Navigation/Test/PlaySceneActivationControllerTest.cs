using BlockBlast.Features.GameFlow.Play;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public class PlaySceneActivationControllerTest
    {
        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.ClearAll();
        }

        [Test]
        public void ActivateGameplaySystems_WhenConfigured_ActivatesSystemsIdempotently()
        {
            var root = new GameObject("PlayRoot");
            var systems = new GameObject("GameplaySystems");

            try
            {
                root.SetActive(false);
                systems.SetActive(false);
                systems.transform.SetParent(root.transform);

                var controller = root.AddComponent<PlaySceneActivationController>();
                controller.GameplaySystems = systems;

                root.SetActive(true);
                InvokeOnEnable(controller);

                Assert.IsFalse(controller.IsGameplayActive, "Gameplay must remain dormant until explicit activation.");
                Assert.IsFalse(systems.activeInHierarchy);

                controller.ActivateGameplaySystems();

                Assert.IsTrue(controller.IsGameplayActive);
                Assert.IsTrue(systems.activeInHierarchy);

                controller.ActivateGameplaySystems();
                Assert.IsTrue(controller.IsGameplayActive, "Activation must be idempotent.");
            }
            finally
            {
                var controller = root != null ? root.GetComponent<PlaySceneActivationController>() : null;
                if (controller != null)
                {
                    InvokeOnDisable(controller);
                }
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ActivateGameplaySystems_WhenUnassigned_LeavesGameplayInactive()
        {
            var root = new GameObject("PlayRoot");
            try
            {
                var controller = root.AddComponent<PlaySceneActivationController>();
                controller.GameplaySystems = null;

                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "[PlaySceneActivationController] Gameplay systems must be assigned.");
                controller.ActivateGameplaySystems();

                Assert.IsFalse(controller.IsGameplayActive);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OnEnable_RegistersRouteActivationService_AndLeavesSystemsDormant()
        {
            var root = new GameObject("PlayRoot");
            var systems = new GameObject("GameplaySystems");

            try
            {
                root.SetActive(false);
                systems.SetActive(false);
                systems.transform.SetParent(root.transform);

                var controller = root.AddComponent<PlaySceneActivationController>();
                controller.GameplaySystems = systems;

                root.SetActive(true);
                InvokeOnEnable(controller);

                Assert.IsTrue(ServiceLocator.TryGet<IPlayRouteActivationService>(out var service));
                Assert.AreSame(controller, service);
                Assert.IsFalse(controller.IsGameplayActive, "Systems must stay inactive on load.");
                Assert.IsFalse(systems.activeInHierarchy);

                InvokeOnDisable(controller);
                Assert.IsFalse(ServiceLocator.TryGet<IPlayRouteActivationService>(out _), "Service must unregister on disable.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void InvokeOnEnable(PlaySceneActivationController controller)
        {
            typeof(PlaySceneActivationController)
                .GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(controller, null);
        }

        private static void InvokeOnDisable(PlaySceneActivationController controller)
        {
            typeof(PlaySceneActivationController)
                .GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(controller, null);
        }
    }
}
