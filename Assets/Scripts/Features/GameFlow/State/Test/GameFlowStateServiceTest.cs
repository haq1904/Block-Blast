using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Navigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlockBlast.Features.GameFlow.State.Test
{
    [TestFixture]
    public class GameFlowStateServiceTest
    {
        private GameObject _serviceObj;
        private GameFlowStateService _service;
        private FakeNavigator _fakeNavigator;
        private FakeParticipant _fakeParticipant;

        private static long s_GlobalClock;

        [SetUp]
        public void SetUp()
        {
            s_GlobalClock = 0;
            ServiceLocator.ClearAll();

            _fakeNavigator = new FakeNavigator();
            ServiceLocator.Register<IGameSceneNavigator>(_fakeNavigator);

            _fakeParticipant = new FakeParticipant();
            ServiceLocator.Register<ILobbyPlayTransitionParticipant>(_fakeParticipant);

            _serviceObj = new GameObject("TestGameFlowStateService") { hideFlags = HideFlags.HideAndDontSave };
            _service = _serviceObj.AddComponent<GameFlowStateService>();
            _service.InitializeForTest(_fakeNavigator, _fakeParticipant);
        }

        [TearDown]
        public void TearDown()
        {
            if (_serviceObj != null)
            {
                UnityEngine.Object.DestroyImmediate(_serviceObj);
            }
            ServiceLocator.ClearAll();
        }

        [Test]
        public void InitialState_DefaultIsBootstrapping()
        {
            Assert.AreEqual(GameFlowStateId.Bootstrapping, _service.CurrentState);
            Assert.AreEqual(GameFlowStateId.Bootstrapping, _service.LastStableState);
            Assert.IsFalse(_service.IsTransitioning);
        }

        [Test]
        public async Task Bootstrapping_InitializeLobby_LoadsLobbyAndCommits()
        {
            var result = await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Lobby, _service.CurrentState);
            Assert.AreEqual(GameFlowStateId.Lobby, _service.LastStableState);
            Assert.AreEqual(1, _fakeNavigator.LoadCount);
            Assert.AreEqual(GameSceneRoute.Lobby, _fakeNavigator.LastRoute);
        }

        [Test]
        public async Task Lobby_StartPlay_InvokesParticipant_ThenLoadsPlayAndCommits()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            var result = await _service.RequestAsync(GameFlowIntent.StartPlay);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);
            Assert.AreEqual(GameFlowStateId.Playing, _service.LastStableState);
            Assert.AreEqual(1, _fakeParticipant.PrepareCallCount);
            Assert.AreEqual(2, _fakeNavigator.LoadCount);
            Assert.AreEqual(GameSceneRoute.Play, _fakeNavigator.LastRoute);
            Assert.Less(_fakeParticipant.PrepareTimestamp, _fakeNavigator.LoadTimestamp, "Participant must prepare before scene loads.");
        }

        [Test]
        public async Task ParticipantFailure_RestoresLobby_DoesNotLoadScene()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            _fakeParticipant.ThrowOnPrepare = new InvalidOperationException("Participant failed");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Lobby preparation failed"));
            var result = await _service.RequestAsync(GameFlowIntent.StartPlay);

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Lobby, _service.CurrentState);
            Assert.AreEqual(1, _fakeParticipant.RestoreCallCount);
            Assert.AreEqual(1, _fakeNavigator.LoadCount, "Navigator should not have been called for Play.");
        }

        [Test]
        public async Task TransitionInProgress_RejectsDuplicateIntent()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            var tcs = new TaskCompletionSource<bool>();
            _fakeNavigator.LoadOverride = tcs.Task;

            var playTask = _service.RequestAsync(GameFlowIntent.StartPlay);

            var duplicateResult = await _service.RequestAsync(GameFlowIntent.StartPlay);
            Assert.IsFalse(duplicateResult.IsSuccess);
            Assert.That(duplicateResult.RejectionReason, Does.Contain("transition is currently in progress"));

            tcs.SetResult(true);
            var playResult = await playTask;
            Assert.IsTrue(playResult.IsSuccess);
        }

        [Test]
        public async Task InvalidIntent_RejectedWithoutStateChange()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            await _service.RequestAsync(GameFlowIntent.StartPlay);
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);

            var result = await _service.RequestAsync(GameFlowIntent.ReturnHome);

            Assert.IsFalse(result.IsSuccess);
            Assert.That(result.RejectionReason, Does.Contain("not valid from state"));
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);
        }

        [Test]
        public async Task PauseAndResume_TransitionsWithoutSceneReload()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            await _service.RequestAsync(GameFlowIntent.StartPlay);
            int navCallsBefore = _fakeNavigator.LoadCount;

            var pauseResult = await _service.RequestAsync(GameFlowIntent.Pause);
            Assert.IsTrue(pauseResult.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Paused, _service.CurrentState);

            var resumeResult = await _service.RequestAsync(GameFlowIntent.Resume);
            Assert.IsTrue(resumeResult.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);

            Assert.AreEqual(navCallsBefore, _fakeNavigator.LoadCount, "Navigator should not be called for pause/resume.");
        }

        [Test]
        public async Task GameOver_Revive_ReturnsToPlaying()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            await _service.RequestAsync(GameFlowIntent.StartPlay);

            var goResult = await _service.RequestAsync(GameFlowIntent.ReportGameOver);
            Assert.IsTrue(goResult.IsSuccess);
            Assert.AreEqual(GameFlowStateId.GameOver, _service.CurrentState);

            var reviveResult = await _service.RequestAsync(GameFlowIntent.ReviveSucceeded);
            Assert.IsTrue(reviveResult.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);
        }

        [Test]
        public async Task RestartPlay_FromPaused_ReloadsPlayAndCommitsPlaying()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            await _service.RequestAsync(GameFlowIntent.StartPlay);
            await _service.RequestAsync(GameFlowIntent.Pause);

            var restartResult = await _service.RequestAsync(GameFlowIntent.RestartPlay);
            Assert.IsTrue(restartResult.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Playing, _service.CurrentState);
            Assert.AreEqual(1, _fakeNavigator.ReloadCount);
        }

        [Test]
        public async Task PostCommitFailure_TransitionsToRecovering_OrFaulted()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);
            await _service.RequestAsync(GameFlowIntent.StartPlay);
            await _service.RequestAsync(GameFlowIntent.Pause);

            _fakeNavigator.ThrowOnReload = new InvalidOperationException("Reload failed post-commit");
            _fakeNavigator.ThrowOnLoad = new InvalidOperationException("Recovery load failed");

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Route transition failed for intent 'RestartPlay'"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Recovery failed: Recovery load failed"));
            var result = await _service.RequestAsync(GameFlowIntent.RestartPlay);

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Faulted, _service.CurrentState);
        }

        [Test]
        public async Task SubscriberException_DoesNotCorruptTransition()
        {
            _service.StateChanged += _ => throw new InvalidOperationException("Bad subscriber");

            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Bad subscriber"));
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Bad subscriber"));
            var result = await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(GameFlowStateId.Lobby, _service.CurrentState);
        }

        [Test]
        public async Task StartPlay_WhenServiceDestroyedDuringPrepare_RejectsWithoutRestoreOrNavigation()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            var tcs = new TaskCompletionSource<bool>();
            _fakeParticipant.PrepareOverride = async ct =>
            {
                UnityEngine.Object.DestroyImmediate(_serviceObj);
                await tcs.Task;
            };

            var requestTask = _service.RequestAsync(GameFlowIntent.StartPlay);
            tcs.SetCanceled();

            var result = await requestTask;
            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual("Game flow is shutting down.", result.RejectionReason);
            Assert.AreEqual(0, _fakeParticipant.RestoreCallCount);
            Assert.AreEqual(1, _fakeNavigator.LoadCount); // 1 from InitializeLobby
        }

        [Test]
        public async Task StartPlay_WhenPrepareFailsNormally_RestoresLobbyOnceAndReturnsFailed()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            _fakeParticipant.ThrowOnPrepare = new InvalidOperationException("Normal prepare failure");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Lobby preparation failed: Normal prepare failure"));
            var result = await _service.RequestAsync(GameFlowIntent.StartPlay);

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(1, _fakeParticipant.RestoreCallCount);
            Assert.AreEqual(1, _fakeNavigator.LoadCount); // 1 from InitializeLobby
            Assert.AreEqual(GameFlowStateId.Lobby, _service.CurrentState);
        }

        [Test]
        public async Task StartPlay_ForwardsCancellationTokenToNavigator()
        {
            await _service.RequestAsync(GameFlowIntent.InitializeLobby);

            var result = await _service.RequestAsync(GameFlowIntent.StartPlay);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(2, _fakeNavigator.LoadCount); // 1 from InitializeLobby + 1 from StartPlay
            Assert.IsTrue(_fakeNavigator.LastCancellationToken.CanBeCanceled);
        }

        private sealed class FakeNavigator : IGameSceneNavigator
        {
            public int LoadCount { get; private set; }
            public int ReloadCount { get; private set; }
            public GameSceneRoute LastRoute { get; private set; }
            public Task LoadOverride { get; set; }
            public Exception ThrowOnLoad { get; set; }
            public Exception ThrowOnReload { get; set; }
            public long LoadTimestamp { get; private set; }
            public CancellationToken LastCancellationToken { get; private set; }

            public async Task LoadAsync(
                GameSceneRoute route,
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastRoute = route;
                LastCancellationToken = cancellationToken;
                LoadTimestamp = Interlocked.Increment(ref s_GlobalClock);
                if (ThrowOnLoad != null)
                {
                    throw ThrowOnLoad;
                }
                if (LoadOverride != null)
                {
                    await LoadOverride;
                }
            }

            public Task ReloadPlayAsync(
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                ReloadCount++;
                LastCancellationToken = cancellationToken;
                if (ThrowOnReload != null)
                {
                    throw ThrowOnReload;
                }
                return Task.CompletedTask;
            }
        }

        private sealed class FakeParticipant : ILobbyPlayTransitionParticipant
        {
            public int PrepareCallCount { get; private set; }
            public int RestoreCallCount { get; private set; }
            public Exception ThrowOnPrepare { get; set; }
            public Func<CancellationToken, Task> PrepareOverride { get; set; }
            public long PrepareTimestamp { get; private set; }

            public async Task PrepareForPlayAsync(CancellationToken serviceLifetime)
            {
                PrepareCallCount++;
                PrepareTimestamp = Interlocked.Increment(ref s_GlobalClock);
                if (PrepareOverride != null)
                {
                    await PrepareOverride(serviceLifetime);
                }
                if (ThrowOnPrepare != null)
                {
                    throw ThrowOnPrepare;
                }
            }

            public Task RestoreLobbyAfterFailureAsync(CancellationToken serviceLifetime)
            {
                RestoreCallCount++;
                return Task.CompletedTask;
            }
        }
    }
}
