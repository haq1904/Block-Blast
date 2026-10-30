using System.Collections.Generic;
using System.Text.Json;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldCustomizationContractTest
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    [Test]
    public void SyncWorldCustomizationResponse_Success_RoundTripSerialization()
    {
        var snapshot = new WorldCustomizationSnapshotContract
        {
            ProtocolVersion = 1,
            ServerCatalogVersion = 1,
            WorldStateRevision = 10,
            EvaluatedGameCenterRevision = 25,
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
        };

        var response = SyncWorldCustomizationResponse.Success(snapshot);
        string json = JsonSerializer.Serialize(response, _jsonOptions);

        Assert.That(json, Does.Contain("\"status\":\"Success\""));
        Assert.That(json, Does.Contain("\"selectedWorldId\":\"default\""));
        Assert.That(json, Does.Contain("\"errorCode\":null"));

        var deserialized = JsonSerializer.Deserialize<SyncWorldCustomizationResponse>(json, _jsonOptions);
        Assert.That(deserialized, Is.Not.Null);
        Assert.That(deserialized!.Status, Is.EqualTo(SyncWorldCustomizationStatus.Success));
        Assert.That(deserialized.ErrorCode, Is.Null);
        Assert.That(deserialized.Snapshot, Is.Not.Null);
        Assert.That(deserialized.Snapshot!.SelectedWorldId, Is.EqualTo("default"));
        Assert.That(deserialized.Snapshot.WorldStateRevision, Is.EqualTo(10));
        Assert.That(deserialized.Snapshot.EvaluatedGameCenterRevision, Is.EqualTo(25));
    }

    [Test]
    public void SelectWorldResponse_Conflict_ContainsErrorCodeAndSnapshot()
    {
        var snapshot = new WorldCustomizationSnapshotContract
        {
            ProtocolVersion = 1,
            ServerCatalogVersion = 1,
            WorldStateRevision = 15,
            EvaluatedGameCenterRevision = 25,
            SelectedWorldId = "nature",
            EvaluatedAtUnixSeconds = 1700000000
        };

        var response = SelectWorldResponse.Conflict(snapshot);
        string json = JsonSerializer.Serialize(response, _jsonOptions);

        Assert.That(json, Does.Contain("\"status\":\"Conflict\""));
        Assert.That(json, Does.Contain($"\"errorCode\":\"{WorldCustomizationErrors.WorldStateConflict}\""));
        Assert.That(json, Does.Contain("\"selectedWorldId\":\"nature\""));

        var deserialized = JsonSerializer.Deserialize<SelectWorldResponse>(json, _jsonOptions);
        Assert.That(deserialized, Is.Not.Null);
        Assert.That(deserialized!.Status, Is.EqualTo(SelectWorldStatus.Conflict));
        Assert.That(deserialized.ErrorCode, Is.EqualTo(WorldCustomizationErrors.WorldStateConflict));
        Assert.That(deserialized.Snapshot, Is.Not.Null);
        Assert.That(deserialized.Snapshot!.WorldStateRevision, Is.EqualTo(15));
    }

    [Test]
    public void Snapshot_SizeBudget_WellUnder128KiB()
    {
        var snapshot = new WorldCustomizationSnapshotContract
        {
            ProtocolVersion = 1,
            ServerCatalogVersion = 1,
            WorldStateRevision = 1,
            EvaluatedGameCenterRevision = 1,
            SelectedWorldId = "default",
            EvaluatedAtUnixSeconds = 1700000000,
            Worlds = new List<WorldItemContract>()
        };

        for (int i = 0; i < 64; i++)
        {
            var item = new WorldItemContract
            {
                WorldId = $"world_{i:D2}",
                MinimumClientContentVersion = 1,
                IsUnlocked = i % 2 == 0,
                Requirements = new List<WorldRequirementItemContract>()
            };

            for (int r = 0; r < 16; r++)
            {
                item.Requirements.Add(new WorldRequirementItemContract
                {
                    RequirementId = $"world_{i:D2}_req_{r:D2}",
                    CurrentValue = 1000 + r * 50,
                    TargetValue = 2000 + r * 100,
                    IsCompleted = r % 2 == 0
                });
            }

            snapshot.Worlds.Add(item);
        }

        string json = JsonSerializer.Serialize(snapshot, _jsonOptions);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);

        Assert.That(bytes.Length, Is.LessThan(128 * 1024), $"Expected size < 128 KiB but got {bytes.Length} bytes.");
    }
}
