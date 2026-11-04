using System.Reflection;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Play;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class WorldPlayTransitionVfxControllerTest
    {
        private GameObject _controllerObject;
        private WorldPlayTransitionVfxController _controller;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
            _controllerObject = new GameObject("TestWorldPlayTransitionVfxController");
            _controller = _controllerObject.AddComponent<WorldPlayTransitionVfxController>();
            InvokeLifecycle(_controller, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            if (_controllerObject != null)
            {
                DG.Tweening.DOTween.Kill(_controllerObject);
                InvokeLifecycle(_controller, "OnDisable");
                InvokeLifecycle(_controller, "OnDestroy");
                Object.DestroyImmediate(_controllerObject);
            }

            ServiceLocator.ClearAll();
        }

        [Test]
        public void OnEnable_RegistersTransitionService()
        {
            bool found = ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var service);

            Assert.IsTrue(found);
            Assert.AreSame(_controller, service);
            Assert.IsTrue(_controller.IsServiceRegistered);
        }

        [Test]
        public void OnEnable_RepeatedCallsOnSameOwner_IsIdempotent()
        {
            InvokeLifecycle(_controller, "OnEnable");

            bool found = ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var service);
            Assert.IsTrue(found);
            Assert.AreSame(_controller, service);
            Assert.IsTrue(_controller.IsServiceRegistered);
        }

        [Test]
        public void OnEnable_DuplicateController_DisablesDuplicateAndPreservesOriginal()
        {
            LogAssert.Expect(LogType.Warning, "[WorldPlayTransitionVfxController] An active IWorldPlayTransitionVfxService is already registered. Disabling duplicate controller.");

            var duplicateObject = new GameObject("DuplicateController");
            var duplicateController = duplicateObject.AddComponent<WorldPlayTransitionVfxController>();
            InvokeLifecycle(duplicateController, "OnEnable");

            Assert.IsFalse(duplicateController.enabled, "Duplicate controller must disable itself.");
            Assert.IsFalse(duplicateController.IsServiceRegistered, "Duplicate controller must not be registered.");

            bool found = ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var service);
            Assert.IsTrue(found);
            Assert.AreSame(_controller, service, "First controller must remain registered.");

            InvokeLifecycle(duplicateController, "OnDisable");
            InvokeLifecycle(duplicateController, "OnDestroy");
            Object.DestroyImmediate(duplicateObject);

            Assert.IsTrue(ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var afterDestroyService));
            Assert.AreSame(_controller, afterDestroyService, "Destroying duplicate must not unregister original controller.");
        }

        [Test]
        public void OnDisable_UnregistersService()
        {
            InvokeLifecycle(_controller, "OnDisable");

            Assert.IsFalse(_controller.IsServiceRegistered);
            Assert.IsFalse(ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out _), "Service must be unregistered when controller disables.");
        }

        [Test]
        public async Task CoverTableAsync_WithoutView_Completes()
        {
            Task coverTask = _controller.CoverTableAsync();
            await coverTask;

            Assert.IsTrue(_controller.IsCoverRequested);
            Assert.IsTrue(_controller.IsCoverCompleted);
        }

        [Test]
        public async Task RevealTableAsync_WithoutView_CompletesAndClearsCover()
        {
            await _controller.CoverTableAsync();
            Assert.IsTrue(_controller.IsCoverCompleted);

            await _controller.RevealTableAsync();
            Assert.IsFalse(_controller.IsCoverRequested);
            Assert.IsFalse(_controller.IsCoverCompleted);
        }

        [Test]
        public async Task ResetImmediate_ClearsPendingCoverState()
        {
            await _controller.CoverTableAsync();

            _controller.ResetImmediate();

            Assert.IsFalse(_controller.IsCoverRequested);
            Assert.IsFalse(_controller.IsCoverCompleted);
        }

        [Test]
        public async Task RevealTableAsync_WithView_CompletesSuccessfully()
        {
            var view = _controllerObject.AddComponent<PlayTableFogTransitionView>();
            view.HoldBeforeReveal = 0f;
            view.RevealDuration = 0.05f;
            _controller.View = view;

            Task revealTask = _controller.RevealTableAsync();
            DG.Tweening.DOTween.Complete(_controllerObject, true);

            Assert.IsTrue(revealTask.IsCompleted, "Reveal task must be terminal before it is observed in EditMode.");

            await revealTask;

            Assert.IsTrue(revealTask.IsCompletedSuccessfully);
            Assert.IsFalse(_controller.IsCoverRequested);
            Assert.IsFalse(_controller.IsCoverCompleted);
        }

        [Test]
        public void RevealTableAsync_WhileActive_ReturnsSameTaskInstance()
        {
            var view = _controllerObject.AddComponent<PlayTableFogTransitionView>();
            var dummyLeft = new GameObject("DummyLeft").transform;
            dummyLeft.SetParent(_controllerObject.transform);
            view.LeftFogRoot = dummyLeft;
            view.HoldBeforeReveal = 0f;
            view.RevealDuration = 0.5f;
            _controller.View = view;

            Task first = _controller.RevealTableAsync();
            Task second = _controller.RevealTableAsync();

            Assert.AreSame(first, second, "Concurrent calls must return the identical active Task instance.");

            _controller.ResetImmediate();
        }

        [Test]
        public void RevealTableAsync_WhenCanceled_ThrowsOperationCanceledException()
        {
            var view = _controllerObject.AddComponent<PlayTableFogTransitionView>();
            var dummyLeft = new GameObject("DummyLeft").transform;
            dummyLeft.SetParent(_controllerObject.transform);
            view.LeftFogRoot = dummyLeft;
            view.HoldBeforeReveal = 0f;
            view.RevealDuration = 0.5f;
            _controller.View = view;

            using var cts = new System.Threading.CancellationTokenSource();
            Task task = _controller.RevealTableAsync(cts.Token);
            cts.Cancel();

            Assert.ThrowsAsync<System.OperationCanceledException>(async () => await task);
        }

        private static void InvokeLifecycle(WorldPlayTransitionVfxController controller, string methodName)
        {
            typeof(WorldPlayTransitionVfxController)
                .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(controller, null);
        }
    }
}
