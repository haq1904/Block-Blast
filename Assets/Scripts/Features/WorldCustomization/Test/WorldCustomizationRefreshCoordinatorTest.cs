using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.PlayerCloud;
using BlockBlast.Features.PlayerData;
using BlockBlast.Features.PlayerSession;
using BlockBlast.Features.WorldCustomization.Cloud;
using NUnit.Framework;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationRefreshCoordinatorTest
    {
        private sealed class FakeSubmissionService : IGameResultSubmissionService
        {
            public event Action<GameResultSubmissionOutcome> OnResultProcessed;
            public int PendingCount => 0;

            public void Raise(GameResultSubmissionOutcome outcome)
            {
                OnResultProcessed?.Invoke(outcome);
            }

            public Task FlushPendingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public BlockBlast.Features.PlayerData.QueueEnqueueResult Enqueue(BlockBlast.Features.PlayerData.GameResult result) =>
                BlockBlast.Features.PlayerData.QueueEnqueueResult.Success;
        }

        private sealed class FakeWorldService : IWorldCustomizationCloudService
        {
            public WorldCustomizationCloudState State => WorldCustomizationCloudState.Unsynced();
            public event Action<WorldCustomizationCloudState> StateChanged;

            public List<long> InvalidatedRevisions { get; } = new();
            public bool ThrowOnInvalidate { get; set; }

            public void Invalidate(long requiredGameCenterRevision)
            {
                if (ThrowOnInvalidate)
                {
                    throw new InvalidOperationException("Fake invalidate exception");
                }
                InvalidatedRevisions.Add(requiredGameCenterRevision);
            }

            public Task<CloudOperationResult<WorldCustomizationSnapshot>> SyncAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(CloudOperationResult<WorldCustomizationSnapshot>.Success(WorldCustomizationSnapshot.Empty));

            public Task<CloudOperationResult<WorldSelectionCommandResult>> SelectWorldAsync(string worldId, long expectedWorldStateRevision, CancellationToken cancellationToken = default) =>
                Task.FromResult(CloudOperationResult<WorldSelectionCommandResult>.Success(WorldSelectionCommandResult.Selected(worldId, WorldCustomizationSnapshot.Empty)));

            public Task<CloudOperationResult<WorldCustomizationSnapshot>> ResetForIdentityChangeAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(CloudOperationResult<WorldCustomizationSnapshot>.Success(WorldCustomizationSnapshot.Empty));
        }

        private FakeSubmissionService _subService;
        private FakeWorldService _worldService;
        private WorldCustomizationRefreshCoordinator _coordinator;

        [SetUp]
        public void SetUp()
        {
            _subService = new FakeSubmissionService();
            _worldService = new FakeWorldService();
            _coordinator = new WorldCustomizationRefreshCoordinator(_subService, _worldService);
            _coordinator.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _coordinator.Dispose();
        }

        [Test]
        public void HandleResult_NullOrNonAuthoritative_DoesNotInvalidate()
        {
            _subService.Raise(null);
            _subService.Raise(GameResultSubmissionOutcome.Deferred("s1", CloudFailureKind.Offline, "OFFLINE"));
            _subService.Raise(GameResultSubmissionOutcome.Rejected("s2", CloudFailureKind.InvalidPayload, "INVALID"));

            Assert.That(_worldService.InvalidatedRevisions, Is.Empty);
        }

        private static SubmitGameResultResponse CreateResponse(long revision, bool isDuplicate = false)
        {
            var snapshot = new GameCenterSnapshot(
                revision,
                0L,
                0L,
                null,
                null,
                null,
                0L,
                null,
                null,
                null);
            return new SubmitGameResultResponse(snapshot, Array.Empty<string>(), false, isDuplicate);
        }

        [Test]
        public void HandleResult_AcceptedSubmitted_InvalidatesWithSnapshotRevision()
        {
            var response = CreateResponse(42);
            var outcome = GameResultSubmissionOutcome.Submitted("s1", response);

            _subService.Raise(outcome);

            Assert.That(_worldService.InvalidatedRevisions, Is.EqualTo(new[] { 42L }));
        }

        [Test]
        public void HandleResult_DuplicateSubmitted_InvalidatesWithSnapshotRevision()
        {
            var response = CreateResponse(45, isDuplicate: true);
            var outcome = GameResultSubmissionOutcome.Submitted("s1", response);

            _subService.Raise(outcome);

            Assert.That(_worldService.InvalidatedRevisions, Is.EqualTo(new[] { 45L }));
        }

        [Test]
        public void HandleResult_DeferredAfterServerAccepted_InvalidatesWithSnapshotRevision()
        {
            var response = CreateResponse(50);
            var outcome = GameResultSubmissionOutcome.DeferredAfterServerAccepted("s1", response, "ACK_FAILED");

            _subService.Raise(outcome);

            Assert.That(_worldService.InvalidatedRevisions, Is.EqualTo(new[] { 50L }));
        }

        [Test]
        public void HandleResult_Dispose_StopsListening()
        {
            _coordinator.Dispose();

            var response = CreateResponse(10);
            _subService.Raise(GameResultSubmissionOutcome.Submitted("s1", response));

            Assert.That(_worldService.InvalidatedRevisions, Is.Empty);
        }

        [Test]
        public void HandleResult_ServiceThrows_CatchesWithoutThrowingOutOfHandler()
        {
            _worldService.ThrowOnInvalidate = true;

            var response = CreateResponse(10);
            var outcome = GameResultSubmissionOutcome.Submitted("s1", response);

            Assert.DoesNotThrow(() => _subService.Raise(outcome));
        }
    }
}
