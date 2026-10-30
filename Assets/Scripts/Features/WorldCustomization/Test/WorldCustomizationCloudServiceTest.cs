using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.CloudServices.Retry;
using BlockBlast.Features.PlayerSession;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Cloud.Gateway;
using BlockBlast.Features.WorldCustomization.Cloud.Mapping;
using BlockBlast.Features.WorldCustomization.Cloud.Persistence;
using NUnit.Framework;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationCloudServiceTest
    {
        private sealed class FakeInitService : ICloudInitializationService
        {
            public bool IsReady { get; set; } = true;
            public CloudInitializationState State => IsReady ? CloudInitializationState.Ready : CloudInitializationState.NotStarted;
            public string EnvironmentName { get; set; } = "development";
            public string PlayerId { get; set; } = "player_test_1";

            public Task<bool> InitializeAsync() => Task.FromResult(IsReady);
        }

        private sealed class FakeGateway : IWorldCustomizationCloudGateway
        {
            public SyncWorldCustomizationResponse SyncResponse { get; set; }
            public SelectWorldResponse SelectResponse { get; set; }

            public Task<CloudOperationResult<SyncWorldCustomizationResponse>> SyncWorldCustomizationAsync(
                SyncWorldCustomizationRequest request,
                CancellationToken cancellationToken = default)
            {
                if (SyncResponse == null)
                {
                    return Task.FromResult(CloudOperationResult<SyncWorldCustomizationResponse>.Failure(
                        CloudFailureKind.ServiceUnavailable, false, "SERVER_ERROR"));
                }

                return Task.FromResult(CloudOperationResult<SyncWorldCustomizationResponse>.Success(SyncResponse));
            }

            public Task<CloudOperationResult<SelectWorldResponse>> SelectWorldAsync(
                SelectWorldRequest request,
                CancellationToken cancellationToken = default)
            {
                if (SelectResponse == null)
                {
                    return Task.FromResult(CloudOperationResult<SelectWorldResponse>.Failure(
                        CloudFailureKind.ServiceUnavailable, false, "SERVER_ERROR"));
                }

                return Task.FromResult(CloudOperationResult<SelectWorldResponse>.Success(SelectResponse));
            }
        }

        private sealed class FakeMetadata : IWorldCustomizationClientMetadataProvider
        {
            public int ProtocolVersion => 1;
            public int ClientContentVersion => 1;
            public string ClientAppVersion => "1.0.0";
        }

        private sealed class InstantRetryDelay : ICloudRetryDelay
        {
            public Task DelayAsync(int delayMs, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private string _tempDir;
        private FakeInitService _initService;
        private FakeGateway _gateway;
        private FakeMetadata _metadata;
        private FileWorldCustomizationSnapshotCache _cache;
        private WorldCustomizationContractMapper _mapper;
        private WorldCustomizationCloudService _service;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "WorldCustomizationServiceTest_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);

            _initService = new FakeInitService();
            _gateway = new FakeGateway();
            _metadata = new FakeMetadata();
            _cache = new FileWorldCustomizationSnapshotCache(_tempDir);
            _mapper = new WorldCustomizationContractMapper();

            _service = new WorldCustomizationCloudService(
                _initService,
                _gateway,
                _cache,
                _metadata,
                new InstantRetryDelay(),
                _mapper);
        }

        [TearDown]
        public void TearDown()
        {
            _service.Dispose();
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        private static SyncWorldCustomizationResponse CreateValidSyncResponse(long worldRev = 1, long gcRev = 1)
        {
            return new SyncWorldCustomizationResponse
            {
                Status = SyncWorldCustomizationStatus.Success,
                Snapshot = new WorldCustomizationSnapshotContract
                {
                    ProtocolVersion = 1,
                    ServerCatalogVersion = 1,
                    WorldStateRevision = worldRev,
                    EvaluatedGameCenterRevision = gcRev,
                    SelectedWorldId = "default",
                    EvaluatedAtUnixSeconds = 1700000000,
                    Worlds = new List<WorldItemContract>
                    {
                        new()
                        {
                            WorldId = "default",
                            MinimumClientContentVersion = 1,
                            IsUnlocked = true,
                            Requirements = new List<WorldRequirementItemContract>()
                        }
                    }
                }
            };
        }

        [Test]
        public void InitialState_IsUnsyncedAndNonAuthoritative()
        {
            var state = _service.State;
            Assert.That(state.SyncState, Is.EqualTo(CloudSyncState.Uninitialized));
            Assert.That(state.HasAuthoritativeSnapshot, Is.False);
            Assert.That(state.NeedsSync, Is.True);
            Assert.That(state.Snapshot, Is.EqualTo(WorldCustomizationSnapshot.Empty));
        }

        [Test]
        public async Task SyncAsync_Success_UpdatesStateToSynced()
        {
            _gateway.SyncResponse = CreateValidSyncResponse(worldRev: 5, gcRev: 10);

            var changedStates = new List<WorldCustomizationCloudState>();
            _service.StateChanged += changedStates.Add;

            var result = await _service.SyncAsync();

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_service.State.SyncState, Is.EqualTo(CloudSyncState.Ready));
            Assert.That(_service.State.HasAuthoritativeSnapshot, Is.True);
            Assert.That(_service.State.Snapshot.WorldStateRevision, Is.EqualTo(5));
            Assert.That(_service.State.Snapshot.EvaluatedGameCenterRevision, Is.EqualTo(10));
            Assert.That(changedStates.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Invalidate_IncreasesRequiredRevisionAndMarksNeedsSync()
        {
            _service.Invalidate(15);

            Assert.That(_service.State.RequiredGameCenterRevision, Is.EqualTo(15));
            Assert.That(_service.State.NeedsSync, Is.True);
        }

        [Test]
        public async Task SyncAsync_SatisfiesInvalidation_ClearsNeedsSync()
        {
            _service.Invalidate(10);
            _gateway.SyncResponse = CreateValidSyncResponse(worldRev: 1, gcRev: 10);

            await _service.SyncAsync();

            Assert.That(_service.State.NeedsSync, Is.False);
        }

        [Test]
        public async Task SelectWorldAsync_WithoutAuthoritativeSnapshot_FailsBeforeGateway()
        {
            var result = await _service.SelectWorldAsync("default", 0);
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("NO_AUTHORITATIVE_SNAPSHOT"));
        }

        [Test]
        public async Task SelectWorldAsync_WithRevisionMismatch_ReturnsConflictWithoutGatewayCall()
        {
            _gateway.SyncResponse = CreateValidSyncResponse(worldRev: 5, gcRev: 10);
            await _service.SyncAsync();

            var result = await _service.SelectWorldAsync("default", 4); // Expected 4, current is 5
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.Status, Is.EqualTo(WorldSelectionStatus.Conflict));
        }

        [Test]
        public async Task ResetForIdentityChangeAsync_ResetsStateToUnsynced()
        {
            _gateway.SyncResponse = CreateValidSyncResponse(worldRev: 5, gcRev: 10);
            await _service.SyncAsync();
            Assert.That(_service.State.HasAuthoritativeSnapshot, Is.True);

            var resetResult = await _service.ResetForIdentityChangeAsync();
            Assert.That(resetResult.IsSuccess, Is.True);
            Assert.That(_service.State.SyncState, Is.EqualTo(CloudSyncState.Uninitialized));
            Assert.That(_service.State.HasAuthoritativeSnapshot, Is.False);
            Assert.That(_service.ActiveScope, Is.Null);
        }
    }
}
