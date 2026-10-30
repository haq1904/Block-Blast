using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Cloud.Mapping;
using NUnit.Framework;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationContractMapperTest
    {
        private WorldCustomizationContractMapper _mapper;

        [SetUp]
        public void SetUp()
        {
            _mapper = new WorldCustomizationContractMapper();
        }

        private static WorldCustomizationSnapshotContract CreateValidContract()
        {
            return new WorldCustomizationSnapshotContract
            {
                ProtocolVersion = 1,
                ServerCatalogVersion = 1,
                WorldStateRevision = 10,
                EvaluatedGameCenterRevision = 20,
                SelectedWorldId = "default",
                EvaluatedAtUnixSeconds = 1700000000,
                Worlds = new List<WorldItemContract>
                {
                    new()
                    {
                        WorldId = "default",
                        MinimumClientContentVersion = 1,
                        IsUnlocked = true,
                        Requirements = new List<WorldRequirementItemContract>
                        {
                            new()
                            {
                                RequirementId = "req_1",
                                CurrentValue = 5,
                                TargetValue = 5,
                                IsCompleted = true
                            }
                        }
                    }
                }
            };
        }

        [Test]
        public void TryMapSnapshot_ValidContract_SucceedsWithExactValues()
        {
            var contract = CreateValidContract();
            bool ok = _mapper.TryMapSnapshot(contract, out var snapshot, out var error);

            Assert.That(ok, Is.True, error);
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot.ProtocolVersion, Is.EqualTo(1));
            Assert.That(snapshot.ServerCatalogVersion, Is.EqualTo(1));
            Assert.That(snapshot.WorldStateRevision, Is.EqualTo(10));
            Assert.That(snapshot.EvaluatedGameCenterRevision, Is.EqualTo(20));
            Assert.That(snapshot.SelectedWorldId, Is.EqualTo("default"));
            Assert.That(snapshot.ActiveWorldId, Is.EqualTo("default"));
            Assert.That(snapshot.Worlds.Count, Is.EqualTo(1));
            Assert.That(snapshot.Worlds[0].WorldId, Is.EqualTo("default"));
            Assert.That(snapshot.Worlds[0].IsUnlocked, Is.True);
            Assert.That(snapshot.Worlds[0].Requirements.Count, Is.EqualTo(1));
            Assert.That(snapshot.Worlds[0].Requirements[0].IsCompleted, Is.True);
        }

        [Test]
        public void TryMapSnapshot_NullContract_Fails()
        {
            bool ok = _mapper.TryMapSnapshot(null, out var snapshot, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("null"));
        }

        [Test]
        public void TryMapSnapshot_ProtocolMismatch_Fails()
        {
            var contract = CreateValidContract();
            contract.ProtocolVersion = 99;
            bool ok = _mapper.TryMapSnapshot(contract, out _, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("ProtocolVersion"));
        }

        [Test]
        public void TryMapSnapshot_NegativeRevisions_Fails()
        {
            var contract = CreateValidContract();
            contract.WorldStateRevision = -1;
            bool ok = _mapper.TryMapSnapshot(contract, out _, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("WorldStateRevision"));

            contract = CreateValidContract();
            contract.EvaluatedGameCenterRevision = -1;
            ok = _mapper.TryMapSnapshot(contract, out _, out error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("EvaluatedGameCenterRevision"));
        }

        [Test]
        public void TryMapSnapshot_DuplicateWorldId_Fails()
        {
            var contract = CreateValidContract();
            contract.Worlds.Add(new WorldItemContract
            {
                WorldId = "default",
                MinimumClientContentVersion = 1,
                IsUnlocked = true,
                Requirements = new List<WorldRequirementItemContract>()
            });

            bool ok = _mapper.TryMapSnapshot(contract, out _, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("Duplicate WorldId"));
        }

        [Test]
        public void TryMapSnapshot_SelectedWorldNotUnlocked_Fails()
        {
            var contract = CreateValidContract();
            contract.Worlds[0].IsUnlocked = false;

            bool ok = _mapper.TryMapSnapshot(contract, out _, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("not marked as unlocked"));
        }

        [Test]
        public void TryMapSnapshot_InconsistentIsCompleted_Fails()
        {
            var contract = CreateValidContract();
            contract.Worlds[0].Requirements[0].CurrentValue = 10;
            contract.Worlds[0].Requirements[0].TargetValue = 5;
            contract.Worlds[0].Requirements[0].IsCompleted = false; // Inconsistent!

            bool ok = _mapper.TryMapSnapshot(contract, out _, out var error);
            Assert.That(ok, Is.False);
            Assert.That(error, Does.Contain("consistency mismatch"));
        }

        [Test]
        public void TryMapSelectResult_Selected_MapsToSelectedStatus()
        {
            var response = new SelectWorldResponse
            {
                Status = SelectWorldStatus.Selected,
                Snapshot = CreateValidContract()
            };

            bool ok = _mapper.TryMapSelectResult(response, "default", out var result, out var error);
            Assert.That(ok, Is.True, error);
            Assert.That(result.Status, Is.EqualTo(WorldSelectionStatus.Selected));
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.WorldId, Is.EqualTo("default"));
            Assert.That(result.Snapshot, Is.Not.Null);
        }

        [Test]
        public void TryMapSelectResult_Conflict_MapsToConflictStatus()
        {
            var response = new SelectWorldResponse
            {
                Status = SelectWorldStatus.Conflict,
                ErrorCode = "WORLD_REVISION_CONFLICT",
                Snapshot = CreateValidContract()
            };

            bool ok = _mapper.TryMapSelectResult(response, "default", out var result, out var error);
            Assert.That(ok, Is.True, error);
            Assert.That(result.Status, Is.EqualTo(WorldSelectionStatus.Conflict));
            Assert.That(result.IsSuccess, Is.False);
        }

        [Test]
        public void TryMapSelectResult_RejectedLocked_MapsToLockedStatus()
        {
            var response = new SelectWorldResponse
            {
                Status = SelectWorldStatus.Rejected,
                ErrorCode = "WORLD_LOCKED"
            };

            bool ok = _mapper.TryMapSelectResult(response, "desert", out var result, out var error);
            Assert.That(ok, Is.True, error);
            Assert.That(result.Status, Is.EqualTo(WorldSelectionStatus.Locked));
            Assert.That(result.IsSuccess, Is.False);
        }
    }
}
