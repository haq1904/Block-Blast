using System.Collections.Generic;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.Lobby.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Content;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class WorldCustomizationLobbyMapperTest
    {
        private WorldCustomizationCatalogSO _catalog;
        private WorldCustomizationDefinitionSO _defaultDef;
        private WorldCustomizationDefinitionSO _desertDef;
        private WorldUnlockRequirementSO _req1;
        private WorldCustomizationLobbyMapper _mapper;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<WorldCustomizationCatalogSO>();
            _defaultDef = ScriptableObject.CreateInstance<WorldCustomizationDefinitionSO>();
            _defaultDef.SetData("default", "Default World", null, true, 1, null);

            _req1 = ScriptableObject.CreateInstance<WorldUnlockRequirementSO>();
            _req1.SetData("score_100", "Score {0} points", "score_total", 100);

            _desertDef = ScriptableObject.CreateInstance<WorldCustomizationDefinitionSO>();
            _desertDef.SetData("world_desert", "Desert World", null, true, 1, new[] { _req1 });

            _catalog.SetData(1, "default", new[] { _defaultDef, _desertDef });
            _mapper = new WorldCustomizationLobbyMapper();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_defaultDef);
            Object.DestroyImmediate(_desertDef);
            Object.DestroyImmediate(_req1);
        }

        [Test]
        public void Map_NullOrEmptyCatalog_ReturnsEmptyState()
        {
            var result = _mapper.Map(null, null, "default", 0, false);
            Assert.That(result.State, Is.EqualTo(WorldCustomizationLobbyPresentationState.Empty));
            Assert.That(result.TotalCount, Is.EqualTo(0));
            Assert.That(result.CurrentItem, Is.Null);
        }

        [Test]
        public void Map_DefaultWorld_IsAlwaysUnlocked()
        {
            var result = _mapper.Map(_catalog, null, "default", 0, false);
            Assert.That(result.CurrentItem.WorldId, Is.EqualTo("default"));
            Assert.That(result.CurrentItem.IsUnlocked, Is.True);
            Assert.That(result.CurrentItem.IsSelected, Is.True);
            Assert.That(result.CurrentItem.CanSelect, Is.False);
            Assert.That(result.CurrentItem.CanUnselect, Is.False);
        }

        [Test]
        public void Map_NonDefaultWorld_LockedWhenServerSaysLocked()
        {
            var reqItem = new WorldCustomizationSnapshotRequirementItem("score_100", 50, 100, false);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, false, new[] { reqItem });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "default", 1, false);
            Assert.That(result.CurrentItem.WorldId, Is.EqualTo("world_desert"));
            Assert.That(result.CurrentItem.IsUnlocked, Is.False);
            Assert.That(result.CurrentItem.CanSelect, Is.False);
            Assert.That(result.CurrentItem.Requirements.Count, Is.EqualTo(1));
            Assert.That(result.CurrentItem.Requirements[0].CurrentValue, Is.EqualTo(50));
            Assert.That(result.CurrentItem.Requirements[0].TargetValue, Is.EqualTo(100));
            Assert.That(result.CurrentItem.Requirements[0].IsCompleted, Is.False);
        }

        [Test]
        public void Map_NonDefaultWorld_UnlockedAndCanSelectWhenNotSelected()
        {
            var reqItem = new WorldCustomizationSnapshotRequirementItem("score_100", 100, 100, true);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, new[] { reqItem });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "default", 1, false);
            Assert.That(result.CurrentItem.IsUnlocked, Is.True);
            Assert.That(result.CurrentItem.IsSelected, Is.False);
            Assert.That(result.CurrentItem.CanSelect, Is.True);
            Assert.That(result.CurrentItem.CanUnselect, Is.False);
        }

        [Test]
        public void Map_SelectedNonDefaultWorld_CanUnselect()
        {
            var reqItem = new WorldCustomizationSnapshotRequirementItem("score_100", 100, 100, true);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, new[] { reqItem });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "world_desert", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "world_desert", 1, false);
            Assert.That(result.CurrentItem.IsSelected, Is.True);
            Assert.That(result.CurrentItem.CanSelect, Is.False);
            Assert.That(result.CurrentItem.CanUnselect, Is.True);
        }

        [Test]
        public void Map_RequirementMismatch_EntersContentMismatchState()
        {
            // Server item has an unexpected requirement not in local SO
            var surpriseReq = new WorldCustomizationSnapshotRequirementItem("surprise_req", 1, 1, true);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, new[] { surpriseReq });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "default", 0, false);
            Assert.That(result.State, Is.EqualTo(WorldCustomizationLobbyPresentationState.ContentMismatch));
            Assert.That(result.CanNavigate, Is.False);
        }

        [Test]
        public void Map_ServerItemRequiresHigherVersion_EntersUpdateRequiredState()
        {
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 99, true, null);
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "default", 0, false);
            Assert.That(result.State, Is.EqualTo(WorldCustomizationLobbyPresentationState.UpdateRequired));
        }

        [Test]
        public void Map_ServerSelectedWorldIsUnknown_EntersUpdateRequiredState()
        {
            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "future_world_99", 0, null);
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "default", 0, false);
            Assert.That(result.State, Is.EqualTo(WorldCustomizationLobbyPresentationState.UpdateRequired));
        }

        [Test]
        public void Map_OfflineState_DisablesUseAndUnuse()
        {
            var reqItem = new WorldCustomizationSnapshotRequirementItem("score_100", 100, 100, true);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, new[] { reqItem });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
            var cloudState = new WorldCustomizationCloudState(
                CloudSyncState.Offline,
                snapshot,
                hasAuthoritativeSnapshot: true,
                needsSync: true,
                requiredGameCenterRevision: 0,
                errorCode: null);

            var result = _mapper.Map(_catalog, cloudState, "default", 1, false);
            Assert.That(result.State, Is.EqualTo(WorldCustomizationLobbyPresentationState.OfflineCached));
            Assert.That(result.CurrentItem.CanSelect, Is.False);
            Assert.That(result.CurrentItem.CanUnselect, Is.False);
        }
    }
}
