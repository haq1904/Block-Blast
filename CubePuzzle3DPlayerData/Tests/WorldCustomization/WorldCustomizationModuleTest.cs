using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using CubePuzzle3DPlayerData.WorldCustomization.Endpoints;
using CubePuzzle3DPlayerData.WorldCustomization.Persistence;
using CubePuzzle3DPlayerData.WorldCustomization.Progress;
using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

public sealed class FakeWorldCustomizationStateStore : IWorldCustomizationStateStore
{
    public StoredWorldCustomizationState? StoredState { get; set; }
    public string? CurrentWriteLock { get; set; } = "lock_1";
    public bool SimulateMissing { get; set; } = true;
    public string? SimulateLoadError { get; set; }
    public int ConflictsRemainingToThrow { get; set; }

    public int LoadCallCount { get; private set; }
    public int SaveCallCount { get; private set; }

    public Task<WorldCustomizationStateLoadResult> LoadAsync(IExecutionContext context, IGameApiClient gameApiClient, CancellationToken ct = default)
    {
        LoadCallCount++;
        if (SimulateLoadError != null)
        {
            return Task.FromResult(WorldCustomizationStateLoadResult.Fail(SimulateLoadError));
        }

        if (SimulateMissing)
        {
            return Task.FromResult(WorldCustomizationStateLoadResult.Missing());
        }

        return Task.FromResult(WorldCustomizationStateLoadResult.Success(StoredState!, CurrentWriteLock));
    }

    public Task<WorldCustomizationStateSaveResult> SaveAsync(IExecutionContext context, IGameApiClient gameApiClient, StoredWorldCustomizationState state, string? writeLock, CancellationToken ct = default)
    {
        SaveCallCount++;
        if (ConflictsRemainingToThrow > 0)
        {
            ConflictsRemainingToThrow--;
            return Task.FromResult(WorldCustomizationStateSaveResult.Conflict());
        }

        StoredState = state;
        SimulateMissing = false;
        CurrentWriteLock = "lock_" + SaveCallCount;
        return Task.FromResult(WorldCustomizationStateSaveResult.Success());
    }
}

public sealed class FakePlayerProgressSourceReader : IPlayerProgressSourceReader
{
    public PlayerProgressSnapshot Snapshot { get; set; } = PlayerProgressSnapshot.CreateZero(1);
    public string? SimulateError { get; set; }

    public Task<PlayerProgressReadResult> ReadAsync(IExecutionContext context, IGameApiClient gameApiClient, CancellationToken ct = default)
    {
        if (SimulateError != null)
        {
            return Task.FromResult(PlayerProgressReadResult.Fail(SimulateError));
        }

        return Task.FromResult(PlayerProgressReadResult.Success(Snapshot));
    }
}

public sealed class FakeWorldCustomizationClock : IWorldCustomizationClock
{
    public long UtcNowUnixSeconds { get; set; } = 1700000000;
}

[TestFixture]
public sealed class WorldCustomizationModuleTest
{
    private FakeExecutionContext _context = null!;
    private FakeWorldCustomizationStateStore _stateStore = null!;
    private FakePlayerProgressSourceReader _progressReader = null!;
    private FakeWorldCustomizationClock _clock = null!;
    private EmbeddedWorldCustomizationCatalogProvider _catalogProvider = null!;
    private WorldCustomizationModule _module = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new FakeExecutionContext();
        _stateStore = new FakeWorldCustomizationStateStore();
        _progressReader = new FakePlayerProgressSourceReader();
        _clock = new FakeWorldCustomizationClock();
        _catalogProvider = new EmbeddedWorldCustomizationCatalogProvider();

        _module = new WorldCustomizationModule(
            _catalogProvider,
            _progressReader,
            _stateStore,
            _clock);
    }

    [Test]
    public async Task SyncWorldCustomization_MissingState_InitializesDefaultAndSaves()
    {
        var request = new SyncWorldCustomizationRequest
        {
            ProtocolVersion = 1,
            ClientContentVersion = 1
        };

        var response = await _module.SyncWorldCustomization(_context, null!, request);

        Assert.That(response.Status, Is.EqualTo(SyncWorldCustomizationStatus.Success));
        Assert.That(response.Snapshot, Is.Not.Null);
        Assert.That(response.Snapshot!.SelectedWorldId, Is.EqualTo("default"));
        Assert.That(response.Snapshot.WorldStateRevision, Is.EqualTo(1));
        Assert.That(_stateStore.SaveCallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SyncWorldCustomization_NoChanges_DoesNotSave()
    {
        _stateStore.SimulateMissing = false;
        _stateStore.StoredState = StoredWorldCustomizationState.CreateDefault(1700000000, 1);

        var request = new SyncWorldCustomizationRequest
        {
            ProtocolVersion = 1,
            ClientContentVersion = 1
        };

        var response = await _module.SyncWorldCustomization(_context, null!, request);

        Assert.That(response.Status, Is.EqualTo(SyncWorldCustomizationStatus.Success));
        Assert.That(_stateStore.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task SelectWorld_ExpectedRevisionMismatch_ReturnsConflictWithoutSaving()
    {
        _stateStore.SimulateMissing = false;
        _stateStore.StoredState = StoredWorldCustomizationState.CreateDefault(1700000000, 1);
        _stateStore.StoredState.Revision = 5;

        var request = new SelectWorldRequest
        {
            ProtocolVersion = 1,
            ClientContentVersion = 1,
            WorldId = "default",
            ExpectedWorldStateRevision = 4 // Mismatch: 4 != 5
        };

        var response = await _module.SelectWorld(_context, null!, request);

        Assert.That(response.Status, Is.EqualTo(SelectWorldStatus.Conflict));
        Assert.That(response.ErrorCode, Is.EqualTo(WorldCustomizationErrors.WorldStateConflict));
        Assert.That(response.Snapshot, Is.Not.Null);
        Assert.That(response.Snapshot!.WorldStateRevision, Is.EqualTo(5));
        Assert.That(_stateStore.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task SelectWorld_AlreadySelected_ReturnsAlreadySelectedWithoutSave()
    {
        _stateStore.SimulateMissing = false;
        _stateStore.StoredState = StoredWorldCustomizationState.CreateDefault(1700000000, 1);
        _stateStore.StoredState.Revision = 2;
        _stateStore.StoredState.SelectedWorldId = "default";

        var request = new SelectWorldRequest
        {
            ProtocolVersion = 1,
            ClientContentVersion = 1,
            WorldId = "default",
            ExpectedWorldStateRevision = 2
        };

        var response = await _module.SelectWorld(_context, null!, request);

        Assert.That(response.Status, Is.EqualTo(SelectWorldStatus.AlreadySelected));
        Assert.That(_stateStore.SaveCallCount, Is.EqualTo(0));
    }
}
