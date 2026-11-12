using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Navigation;
using BlockBlast.Features.WorldCustomization;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public class TransitionGuardTest
    {
        private List<string> _orderLog;
        private FakeSceneService _fakeSceneService;
        private FakeReadinessService _fakeReadiness;
        private FakePlayRouteActivationService _fakeActivation;
        private FakeWorldGameplaySignalBindingService _fakeBinding;
        private FakeWorldFogService _fakeFog;
        private GameSceneRouteCatalogSO _catalog;
        private GameObject _navigatorObj;
        private GameSceneNavigator _navigator;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
            _orderLog = new List<string>();

            _fakeSceneService = new FakeSceneService(_orderLog);
            ServiceLocator.Register<ISceneService>(_fakeSceneService);

            _fakeReadiness = new FakeReadinessService();
            ServiceLocator.Register<IWorldContentReadinessService>(_fakeReadiness);

            _fakeActivation = new FakePlayRouteActivationService(_orderLog);
            ServiceLocator.Register<BlockBlast.Features.GameFlow.Play.IPlayRouteActivationService>(_fakeActivation);

            _fakeBinding = new FakeWorldGameplaySignalBindingService(_orderLog);
            ServiceLocator.Register<IWorldGameplaySignalBindingService>(_fakeBinding);

            _fakeFog = new FakeWorldFogService(_orderLog);
            ServiceLocator.Register<BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService>(_fakeFog);

            _catalog = ScriptableObject.CreateInstance<GameSceneRouteCatalogSO>();
            _catalog.SetIndexesForTesting(1, 2, 3);

            _navigatorObj = new GameObject("TestNavigator");
            _navigator = _navigatorObj.AddComponent<GameSceneNavigator>();
            _navigator.RouteCatalog = _catalog;
        }

        [TearDown]
        public void TearDown()
        {
            if (_navigatorObj != null)
            {
                UnityEngine.Object.DestroyImmediate(_navigatorObj);
            }

            if (_catalog != null)
            {
                UnityEngine.Object.DestroyImmediate(_catalog);
            }

            ServiceLocator.ClearAll();
        }

        [Test]
        public async Task LoadAsync_ForwardsCorrectRequestToSceneService()
        {
            await _navigator.LoadAsync(GameSceneRoute.Intro, SceneTransitionPresentation.None, 0f);

            Assert.AreEqual(1, _fakeSceneService.LoadCallCount);
            Assert.AreEqual(1, _fakeSceneService.LastRequest.SceneBuildIndex);
            Assert.AreEqual(SceneTransitionPresentation.None, _fakeSceneService.LastRequest.Presentation);
        }

        [Test]
        public async Task LoadAsync_LobbyWithLoadingScreen_LoadsWorldLobbyAndUnloadsPlayIntro()
        {
            await _navigator.LoadAsync(GameSceneRoute.Lobby, SceneTransitionPresentation.LoadingScreen, 0.5f);

            Assert.AreEqual(1, _fakeSceneService.AdditiveCallCount);
            Assert.AreEqual(2, _fakeSceneService.LastAdditiveRequest.TargetSceneBuildIndex);
            Assert.AreEqual(4, _fakeSceneService.LastAdditiveRequest.ActiveSceneBuildIndex);
            CollectionAssert.AreEqual(new[] { 4, 2 }, _fakeSceneService.LastAdditiveRequest.LoadBuildIndexes);
            CollectionAssert.AreEqual(new[] { 3, 1 }, _fakeSceneService.LastAdditiveRequest.UnloadBuildIndexes);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _fakeSceneService.LastAdditiveRequest.Presentation);
            Assert.AreEqual(0.5f, _fakeSceneService.LastAdditiveRequest.MinimumVisibleDuration, 0.0001f);
        }

        [Test]
        public async Task ReloadPlayAsync_ForwardsCorrectRequestToSceneService()
        {
            await _navigator.ReloadPlayAsync(SceneTransitionPresentation.LoadingScreen, 0.5f);

            Assert.AreEqual(1, _fakeSceneService.ReloadCallCount);
            Assert.AreEqual(3, _fakeSceneService.LastReloadRequest.TargetSceneBuildIndex);
            Assert.AreEqual(4, _fakeSceneService.LastReloadRequest.BaseActiveSceneBuildIndex);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _fakeSceneService.LastReloadRequest.Presentation);
            Assert.AreEqual(0.5f, _fakeSceneService.LastReloadRequest.MinimumVisibleDuration, 0.0001f);
        }

        [Test]
        public async Task LoadAsync_PlayWithoutLoadingScreen_ActivatesPlayAndUnloadsLobby()
        {
            await _navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f);

            Assert.AreEqual(1, _fakeSceneService.AdditiveCallCount);
            Assert.AreEqual(3, _fakeSceneService.LastAdditiveRequest.TargetSceneBuildIndex);
            Assert.AreEqual(4, _fakeSceneService.LastAdditiveRequest.ActiveSceneBuildIndex);
            CollectionAssert.AreEqual(new[] { 4, 3 }, _fakeSceneService.LastAdditiveRequest.LoadBuildIndexes);
            CollectionAssert.AreEqual(new[] { 2, 1 }, _fakeSceneService.LastAdditiveRequest.UnloadBuildIndexes);
            Assert.AreEqual(SceneTransitionPresentation.None, _fakeSceneService.LastAdditiveRequest.Presentation);
            Assert.AreEqual(0f, _fakeSceneService.LastAdditiveRequest.MinimumVisibleDuration, 0.0001f);
        }

        [Test]
        public async Task LoadAsync_Play_FollowsStrictActivationBindRevealOrder()
        {
            await _navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f);

            int activateIndex = _orderLog.IndexOf("ActivateGameplaySystems");
            int bindIndex = _orderLog.IndexOf("TryBindFromServiceLocator");
            int revealIndex = _orderLog.IndexOf("RevealTableAsync");

            Assert.AreNotEqual(-1, activateIndex);
            Assert.AreNotEqual(-1, bindIndex);
            Assert.AreNotEqual(-1, revealIndex);

            Assert.Less(activateIndex, bindIndex, "Gameplay activation must precede binding.");
            Assert.Less(bindIndex, revealIndex, "Binding and score snapshot must precede fog reveal.");
        }

        [Test]
        public async Task ReloadPlayAsync_UnbindsBeforeReload_AndBindsNewBeforeReveal()
        {
            await _navigator.ReloadPlayAsync(SceneTransitionPresentation.LoadingScreen, 0.5f);

            int unbindIndex = _orderLog.IndexOf("UnbindGameplayServices");
            int reloadStartIndex = _orderLog.IndexOf("ReloadStarted");
            int activateIndex = _orderLog.IndexOf("ActivateGameplaySystems");
            int bindIndex = _orderLog.IndexOf("TryBindFromServiceLocator");
            int revealIndex = _orderLog.IndexOf("RevealTableAsync");

            Assert.AreNotEqual(-1, unbindIndex);
            Assert.AreNotEqual(-1, reloadStartIndex);
            Assert.AreNotEqual(-1, activateIndex);
            Assert.AreNotEqual(-1, bindIndex);
            Assert.AreNotEqual(-1, revealIndex);

            Assert.Less(unbindIndex, reloadStartIndex, "Old gameplay services must be unbound before reload starts.");
            Assert.Less(reloadStartIndex, activateIndex, "Activation occurs after reload.");
            Assert.Less(activateIndex, bindIndex, "New services activated before bind.");
            Assert.Less(bindIndex, revealIndex, "New services bound before reveal.");
        }

        [Test]
        public void LoadAsync_Play_WhenActivationFails_ThrowsAndLeavesUnbound()
        {
            _fakeActivation.FailActivation = true;

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await _navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f);
            });

            Assert.That(ex.Message, Does.Contain("gameplay systems are not active"));
            Assert.AreEqual(0, _fakeBinding.BindCallCount, "Binding must not be called when activation fails.");
        }

        [Test]
        public void LoadAsync_WhenCallerTokenCancelled_ThrowsOperationCanceledExceptionAndDoesNotReveal()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () =>
            {
                await _navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f, cts.Token);
            });

            Assert.IsFalse(_fakeActivation.IsGameplayActive);
            Assert.IsFalse(_fakeFog.IsCovered);
        }

        private sealed class FakeSceneService : ISceneService
        {
            private readonly List<string> _log;

            public FakeSceneService(List<string> log) => _log = log;

            public bool IsTransitioning { get; set; }
            public int LoadCallCount { get; private set; }
            public SceneLoadRequest LastRequest { get; private set; }
            public int AdditiveCallCount { get; private set; }
            public AdditiveSceneTransitionRequest LastAdditiveRequest { get; private set; }
            public int ReloadCallCount { get; private set; }
            public AdditiveSceneReloadRequest LastReloadRequest { get; private set; }
            public CancellationToken LastCancellationToken { get; private set; }

            public Task LoadSceneAsync(SceneLoadRequest request, CancellationToken cancellationToken = default)
            {
                LoadCallCount++;
                LastRequest = request;
                LastCancellationToken = cancellationToken;
                return Task.CompletedTask;
            }

            public Task TransitionAdditiveAsync(AdditiveSceneTransitionRequest request, CancellationToken cancellationToken = default)
            {
                AdditiveCallCount++;
                LastAdditiveRequest = request;
                LastCancellationToken = cancellationToken;
                return Task.CompletedTask;
            }

            public async Task TransitionAdditiveWithRevealGateAsync(
                AdditiveSceneTransitionRequest request,
                Func<CancellationToken, Task> beforeRevealAsync,
                CancellationToken cancellationToken = default)
            {
                AdditiveCallCount++;
                LastAdditiveRequest = request;
                LastCancellationToken = cancellationToken;
                cancellationToken.ThrowIfCancellationRequested();
                if (beforeRevealAsync != null)
                {
                    await beforeRevealAsync(cancellationToken);
                }
            }

            public Task ReloadAdditiveSceneAsync(AdditiveSceneReloadRequest request, CancellationToken cancellationToken = default)
            {
                ReloadCallCount++;
                LastReloadRequest = request;
                return Task.CompletedTask;
            }

            public async Task ReloadAdditiveSceneAsync(
                AdditiveSceneReloadRequest request,
                Func<CancellationToken, Task> beforeRevealAsync,
                CancellationToken cancellationToken = default)
            {
                ReloadCallCount++;
                LastReloadRequest = request;
                _log.Add("ReloadStarted");
                if (beforeRevealAsync != null)
                {
                    await beforeRevealAsync(cancellationToken);
                }
            }
        }

        private sealed class FakeReadinessService : IWorldContentReadinessService
        {
            public WorldContentPresentation DesiredPresentation { get; set; } = WorldContentPresentation.None;
            public bool IsSelectedContentReady { get; set; } = true;
            public int EnsureReadyCallCount { get; private set; }

            public Task EnsureSelectedContentReadyAsync(
                WorldContentPresentation presentation,
                CancellationToken cancellationToken = default)
            {
                EnsureReadyCallCount++;
                DesiredPresentation = presentation;
                return Task.CompletedTask;
            }
        }

        private sealed class FakeWorldGameplaySignalBindingService : IWorldGameplaySignalBindingService
        {
            private readonly List<string> _log;
            public int BindCallCount { get; private set; }
            public int UnbindCallCount { get; private set; }
            public bool FailBinding { get; set; }

            public FakeWorldGameplaySignalBindingService(List<string> log) => _log = log;

            public bool TryBindFromServiceLocator(out string error)
            {
                BindCallCount++;
                _log.Add("TryBindFromServiceLocator");
                if (FailBinding)
                {
                    error = "Fake binding failure.";
                    return false;
                }
                error = null;
                return true;
            }

            public void UnbindGameplayServices()
            {
                UnbindCallCount++;
                _log.Add("UnbindGameplayServices");
            }
        }

        private sealed class FakeWorldFogService : BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService
        {
            private readonly List<string> _log;
            public bool IsReady => true;
            public bool IsCovered { get; set; }

            public FakeWorldFogService(List<string> log) => _log = log;

            public Task CoverTableAsync(CancellationToken cancellationToken = default)
            {
                _log.Add("CoverTableAsync");
                IsCovered = true;
                return Task.CompletedTask;
            }

            public Task RevealTableAsync(CancellationToken cancellationToken = default)
            {
                _log.Add("RevealTableAsync");
                IsCovered = false;
                return Task.CompletedTask;
            }

            public void ResetImmediate()
            {
                _log.Add("ResetImmediate");
                IsCovered = false;
            }
        }

        private sealed class FakePlayRouteActivationService : BlockBlast.Features.GameFlow.Play.IPlayRouteActivationService
        {
            private readonly List<string> _log;
            public bool FailActivation { get; set; }
            public bool IsGameplayActive { get; private set; }

            public FakePlayRouteActivationService(List<string> log) => _log = log;

            public void ActivateGameplaySystems()
            {
                _log.Add("ActivateGameplaySystems");
                if (!FailActivation)
                {
                    IsGameplayActive = true;
                }
            }
        }
    }
}
