using System;
using System.Collections.Generic;
using System.IO;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Cloud.Persistence;
using NUnit.Framework;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationSnapshotCacheTest
    {
        private string _tempDir;
        private FileWorldCustomizationSnapshotCache _cache;
        private WorldCustomizationCacheScope _scope;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "WorldCustomizationCacheTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _cache = new FileWorldCustomizationSnapshotCache(_tempDir);
            _scope = new WorldCustomizationCacheScope("development", "player_123_abc");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        private static WorldCustomizationSnapshot CreateTestSnapshot(long worldRev, long gcRev, string worldId = "default")
        {
            return new WorldCustomizationSnapshot(
                protocolVersion: 1,
                serverCatalogVersion: 1,
                worldStateRevision: worldRev,
                evaluatedGameCenterRevision: gcRev,
                selectedWorldId: worldId,
                evaluatedAtUnixSeconds: 1700000000,
                worlds: new List<WorldCustomizationSnapshotItem>
                {
                    new(worldId, 1, true, new List<WorldCustomizationSnapshotRequirementItem>
                    {
                        new("req_1", 10, 10, true)
                    })
                });
        }

        [Test]
        public void Scope_HashedPlayerId_DoesNotContainRawPlayerId()
        {
            Assert.That(_scope.HashedPlayerId, Does.Not.Contain("player_123_abc"));
            Assert.That(_scope.GetRelativeDirectoryPath(), Does.Not.Contain("player_123_abc"));
            Assert.That(_scope.GetRelativeDirectoryPath(), Does.StartWith("development"));
        }

        [Test]
        public void SaveAndTryLoad_ValidSnapshot_RoundtripsSuccessfully()
        {
            var original = CreateTestSnapshot(5, 10, "default");
            bool saved = _cache.Save(_scope, original);
            Assert.That(saved, Is.True);

            bool loaded = _cache.TryLoad(_scope, out var result);
            Assert.That(loaded, Is.True);
            Assert.That(result, Is.Not.Null);
            Assert.That(result.WorldStateRevision, Is.EqualTo(5));
            Assert.That(result.EvaluatedGameCenterRevision, Is.EqualTo(10));
            Assert.That(result.SelectedWorldId, Is.EqualTo("default"));
            Assert.That(result.Worlds.Count, Is.EqualTo(1));
            Assert.That(result.Worlds[0].WorldId, Is.EqualTo("default"));
        }

        [Test]
        public void Save_DominanceRule_RejectsRegressingWorldRevision()
        {
            var initial = CreateTestSnapshot(5, 10);
            Assert.That(_cache.Save(_scope, initial), Is.True);

            var regressed = CreateTestSnapshot(4, 10);
            bool saved = _cache.Save(_scope, regressed);
            Assert.That(saved, Is.False);

            _cache.TryLoad(_scope, out var current);
            Assert.That(current.WorldStateRevision, Is.EqualTo(5));
        }

        [Test]
        public void Save_DominanceRule_RejectsRegressingGameCenterRevision()
        {
            var initial = CreateTestSnapshot(5, 10);
            Assert.That(_cache.Save(_scope, initial), Is.True);

            var regressed = CreateTestSnapshot(5, 9);
            bool saved = _cache.Save(_scope, regressed);
            Assert.That(saved, Is.False);

            _cache.TryLoad(_scope, out var current);
            Assert.That(current.EvaluatedGameCenterRevision, Is.EqualTo(10));
        }

        [Test]
        public void TryLoad_CorruptPrimary_FallsBackToBackup()
        {
            var snapshot1 = CreateTestSnapshot(1, 1);
            Assert.That(_cache.Save(_scope, snapshot1), Is.True);

            var snapshot2 = CreateTestSnapshot(2, 2);
            Assert.That(_cache.Save(_scope, snapshot2), Is.True);

            string filePath = _cache.GetScopedFilePath(_scope);
            File.WriteAllText(filePath, "{ corrupt json ... invalid }");

            bool loaded = _cache.TryLoad(_scope, out var recovered);
            Assert.That(loaded, Is.True);
            Assert.That(recovered, Is.Not.Null);
            Assert.That(recovered.WorldStateRevision, Is.EqualTo(1));
        }

        [Test]
        public void Clear_RemovesAllScopedCacheFiles()
        {
            var snapshot = CreateTestSnapshot(1, 1);
            _cache.Save(_scope, snapshot);

            string filePath = _cache.GetScopedFilePath(_scope);
            Assert.That(File.Exists(filePath), Is.True);

            _cache.Clear(_scope);
            Assert.That(File.Exists(filePath), Is.False);
            Assert.That(File.Exists(filePath + ".bak"), Is.False);
            Assert.That(_cache.TryLoad(_scope, out _), Is.False);
        }
    }
}
