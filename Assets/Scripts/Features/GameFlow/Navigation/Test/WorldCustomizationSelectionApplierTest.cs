using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.Lobby.WorldCustomization;
using BlockBlast.Features.WorldCustomization;
using NUnit.Framework;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class WorldCustomizationSelectionApplierTest
    {
        private sealed class FakeWorldService : IWorldService
        {
            public string SelectedWorldId { get; set; } = "default";
            public WorldCatalogSO Catalog => null;
            public IReadOnlyList<IWorldEnvironmentHost> RegisteredHosts => Array.Empty<IWorldEnvironmentHost>();
            public event Action<WorldDefinition> SelectedWorldChanged;

            public int ChangeCallsCount { get; private set; }
            public bool FailNextChange { get; set; }

            public Task<WorldChangeResult> ChangeWorldAsync(string worldId, CancellationToken cancellationToken = default)
            {
                ChangeCallsCount++;
                if (FailNextChange)
                {
                    return Task.FromResult(WorldChangeResult.Failed("Fake staging failure"));
                }

                SelectedWorldId = worldId;
                return Task.FromResult(WorldChangeResult.Success());
            }

            public bool TryGetWorld(string worldId, out WorldDefinition definition)
            {
                definition = new WorldDefinition(worldId, worldId, null, null, null, null);
                return true;
            }

            public bool TryGetSelectedWorld(out WorldDefinition definition)
            {
                return TryGetWorld(SelectedWorldId, out definition);
            }
        }

        private FakeWorldService _worldService;
        private WorldCustomizationSelectionApplier _applier;

        [SetUp]
        public void SetUp()
        {
            _worldService = new FakeWorldService();
            _applier = new WorldCustomizationSelectionApplier(_worldService);
        }

        [TearDown]
        public void TearDown()
        {
            _applier.Dispose();
        }

        [Test]
        public async Task ApplySelectionAsync_ValidWorld_ChangesWorldAndUpdatesLastApplied()
        {
            bool success = await _applier.ApplySelectionAsync("world_desert");

            Assert.That(success, Is.True);
            Assert.That(_worldService.SelectedWorldId, Is.EqualTo("world_desert"));
            Assert.That(_applier.LastAppliedWorldId, Is.EqualTo("world_desert"));
            Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ApplySelectionAsync_SameWorldTwice_SkipsSecondCall()
        {
            await _applier.ApplySelectionAsync("world_desert");
            bool second = await _applier.ApplySelectionAsync("world_desert");

            Assert.That(second, Is.True);
            Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(1)); // Skipped!
        }

        [Test]
        public async Task ApplySelectionAsync_EmptyOrNull_ReturnsFalseWithoutCallingService()
        {
            bool r1 = await _applier.ApplySelectionAsync(null);
            bool r2 = await _applier.ApplySelectionAsync("");

            Assert.That(r1, Is.False);
            Assert.That(r2, Is.False);
            Assert.That(_worldService.ChangeCallsCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ApplySelectionAsync_ServiceFailure_ReturnsFalseAndDoesNotAdvanceLastApplied()
        {
            _worldService.FailNextChange = true;
            bool success = await _applier.ApplySelectionAsync("world_broken");

            Assert.That(success, Is.False);
            Assert.That(_applier.LastAppliedWorldId, Is.EqualTo("default")); // Retains previous safe world
        }
    }
}
