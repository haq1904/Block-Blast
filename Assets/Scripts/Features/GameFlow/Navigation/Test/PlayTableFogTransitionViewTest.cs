using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Play;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class PlayTableFogTransitionViewTest
    {
        private GameObject _viewObj;
        private PlayTableFogTransitionView _view;
        private GameObject _leftRootObj;
        private GameObject _rightRootObj;

        [SetUp]
        public void SetUp()
        {
            _viewObj = new GameObject("TestPlayTableFogTransitionView");
            _view = _viewObj.AddComponent<PlayTableFogTransitionView>();

            _leftRootObj = new GameObject("LeftFogRoot");
            _rightRootObj = new GameObject("RightFogRoot");
            _leftRootObj.transform.SetParent(_viewObj.transform);
            _rightRootObj.transform.SetParent(_viewObj.transform);

            _view.LeftFogRoot = _leftRootObj.transform;
            _view.RightFogRoot = _rightRootObj.transform;
            _view.HoldBeforeReveal = 0f;
            _view.RevealDuration = 0.05f;
            _view.CoverDuration = 0.05f;
            _view.ResetImmediate();
        }

        [TearDown]
        public void TearDown()
        {
            if (_viewObj != null)
            {
                DOTween.Kill(_viewObj);
                UnityEngine.Object.DestroyImmediate(_viewObj);
            }
        }

        [Test]
        public async Task PlayRevealAsync_NaturalCompletion_CompletesSuccessfullyWithoutCancellation()
        {
            Task revealTask = _view.PlayRevealAsync(CancellationToken.None);

            DOTween.Complete(_viewObj, true);

            Assert.IsTrue(revealTask.IsCompleted, "Reveal task must be terminal before it is observed in EditMode.");

            await revealTask;

            Assert.IsTrue(revealTask.IsCompletedSuccessfully, "Reveal task must complete successfully.");
            Assert.IsFalse(revealTask.IsCanceled, "Reveal task must not be marked canceled.");
            Assert.IsFalse(_view.IsCovered, "IsCovered must be false after reveal.");

            Assert.AreEqual(_view.LeftStartPosition, _leftRootObj.transform.localPosition);
            Assert.AreEqual(_view.RightStartPosition, _rightRootObj.transform.localPosition);
            Assert.AreEqual(new Vector3(0.92f, 0.92f, 0.92f), _leftRootObj.transform.localScale);
            Assert.AreEqual(new Vector3(0.92f, 0.92f, 0.92f), _rightRootObj.transform.localScale);
        }

        [Test]
        public void PlayRevealAsync_WhenCallerTokenCancelled_CancelsTaskAndRestoresCanonicalPositions()
        {
            using var cts = new CancellationTokenSource();
            Task revealTask = _view.PlayRevealAsync(cts.Token);

            cts.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(async () => await revealTask);

            Assert.AreEqual(_view.LeftStartPosition, _leftRootObj.transform.localPosition);
            Assert.AreEqual(_view.RightStartPosition, _rightRootObj.transform.localPosition);
            Assert.IsFalse(_view.IsCovered);
        }

        [Test]
        public void ResetImmediate_WhileRevealRunning_CancelsPendingTask()
        {
            Task revealTask = _view.PlayRevealAsync(CancellationToken.None);

            _view.ResetImmediate();

            Assert.ThrowsAsync<OperationCanceledException>(async () => await revealTask);
            Assert.IsFalse(_view.IsCovered);
        }

        [Test]
        public async Task PlayRevealAsync_ReEntryAfterSuccess_SecondRevealRunsAndSucceeds()
        {
            Task firstReveal = _view.PlayRevealAsync(CancellationToken.None);
            DOTween.Complete(_viewObj, true);
            Assert.IsTrue(firstReveal.IsCompleted, "First reveal must be terminal before it is observed in EditMode.");
            await firstReveal;

            Task secondReveal = _view.PlayRevealAsync(CancellationToken.None);
            DOTween.Complete(_viewObj, true);
            Assert.IsTrue(secondReveal.IsCompleted, "Second reveal must be terminal before it is observed in EditMode.");
            await secondReveal;

            Assert.IsTrue(firstReveal.IsCompletedSuccessfully);
            Assert.IsTrue(secondReveal.IsCompletedSuccessfully);
        }

        [Test]
        public async Task PlayCoverAsync_NaturalCompletion_CompletesSuccessfullyAndSetsCovered()
        {
            Task coverTask = _view.PlayCoverAsync(CancellationToken.None);

            DOTween.Complete(_viewObj, true);

            Assert.IsTrue(coverTask.IsCompleted, "Cover task must be terminal before it is observed in EditMode.");

            await coverTask;

            Assert.IsTrue(coverTask.IsCompletedSuccessfully);
            Assert.IsFalse(coverTask.IsCanceled);
            Assert.IsTrue(_view.IsCovered);

            Assert.AreEqual(_view.LeftCoverPosition, _leftRootObj.transform.localPosition);
            Assert.AreEqual(_view.RightCoverPosition, _rightRootObj.transform.localPosition);
            Assert.AreEqual(Vector3.one, _leftRootObj.transform.localScale);
            Assert.AreEqual(Vector3.one, _rightRootObj.transform.localScale);
        }

        [Test]
        public void PlayCoverAsync_WhenCallerTokenCancelled_CancelsTask()
        {
            using var cts = new CancellationTokenSource();
            Task coverTask = _view.PlayCoverAsync(cts.Token);

            cts.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(async () => await coverTask);
            Assert.IsFalse(_view.IsCovered);
        }
    }
}
