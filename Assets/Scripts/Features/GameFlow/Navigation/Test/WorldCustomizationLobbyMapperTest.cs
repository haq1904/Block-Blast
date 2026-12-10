using System.Collections.Generic;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.Lobby.WorldCustomization;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Content;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class WorldCustomizationLobbyMapperTest
    {
        private WorldCatalogSO _catalog;
        private WorldDefinition _defaultDef;
        private WorldDefinition _desertDef;
        private WorldUnlockRequirementSO _req1;
        private WorldCustomizationLobbyMapper _mapper;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<WorldCatalogSO>();
            _defaultDef = new WorldDefinition("default", "Default World", null, "Assets/Scenes/WorldContent/World_Default.unity", 1, null);

            _req1 = ScriptableObject.CreateInstance<WorldUnlockRequirementSO>();
            _req1.SetData("score_100", "Score {0} points", "score_total", 100);

            _desertDef = new WorldDefinition("world_desert", "Desert World", null, "Assets/Scenes/WorldContent/World_Desert.unity", 1, new[] { _req1 });

            _catalog.SetData(1, "default", new[] { _defaultDef, _desertDef });
            _mapper = new WorldCustomizationLobbyMapper();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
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
        }

        [Test]
        public void Map_SelectedNonDefaultWorld_CannotSelectAgain()
        {
            var reqItem = new WorldCustomizationSnapshotRequirementItem("score_100", 100, 100, true);
            var desertItem = new WorldCustomizationSnapshotItem("world_desert", 1, true, new[] { reqItem });
            var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);

            var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "world_desert", 0, new[] { defaultItem, desertItem });
            var cloudState = WorldCustomizationCloudState.Synced(snapshot);

            var result = _mapper.Map(_catalog, cloudState, "world_desert", 1, false);
            Assert.That(result.CurrentItem.IsSelected, Is.True);
            Assert.That(result.CurrentItem.CanSelect, Is.False);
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
        public void Map_OfflineState_DisablesSelection()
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
        }

        [Test]
        public void Map_ZeroRequirementWorldNotInServerSnapshot_IsUnlockedAndActionableLocally()
        {
            var desertOasisDef = new WorldDefinition("desert_oasis", "Desert Oasis", null, "Assets/Scenes/WorldContent/World_DesertOasis.unity", 2, null);
            var localCatalog = ScriptableObject.CreateInstance<WorldCatalogSO>();
            try
            {
                localCatalog.SetData(2, "default", new[] { _defaultDef, desertOasisDef });

                var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
                var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem });
                var cloudState = WorldCustomizationCloudState.Synced(snapshot);

                // Viewing undeployed 0-requirement world while Classic is active
                var viewOasis = _mapper.Map(localCatalog, cloudState, "default", 1, false);
                Assert.That(viewOasis.CurrentItem.WorldId, Is.EqualTo("desert_oasis"));
                Assert.That(viewOasis.CurrentItem.IsUnlocked, Is.True);
                Assert.That(viewOasis.CurrentItem.IsSelected, Is.False);
                Assert.That(viewOasis.CurrentItem.CanSelect, Is.True);

                // After applying desert_oasis locally, it stays selected and cannot be clicked again
                var selectedOasis = _mapper.Map(localCatalog, cloudState, "desert_oasis", 1, false);
                Assert.That(selectedOasis.CurrentItem.IsSelected, Is.True);
                Assert.That(selectedOasis.CurrentItem.CanSelect, Is.False);

                // While viewing Classic during local desert_oasis usage, Classic allows selecting back to default
                var viewingClassic = _mapper.Map(localCatalog, cloudState, "desert_oasis", 0, false);
                Assert.That(viewingClassic.CurrentItem.WorldId, Is.EqualTo("default"));
                Assert.That(viewingClassic.CurrentItem.IsSelected, Is.False);
                Assert.That(viewingClassic.CurrentItem.CanSelect, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(localCatalog);
            }
        }

        [Test]
        public void Map_PreferLocalAppliedSelection_HonorsLocalChoiceOverStaleServerSnapshot()
        {
            var desertOasisDef = new WorldDefinition("desert_oasis", "Desert Oasis", null, "Assets/Scenes/WorldContent/World_DesertOasis.unity", 2, null);
            var localCatalog = ScriptableObject.CreateInstance<WorldCatalogSO>();
            try
            {
                localCatalog.SetData(2, "default", new[] { _defaultDef, desertOasisDef });

                var defaultItem = new WorldCustomizationSnapshotItem("default", 1, true, null);
                var desertItem = new WorldCustomizationSnapshotItem("desert_oasis", 2, true, null);
                var snapshot = new WorldCustomizationSnapshot(1, 1, 1, 1, "default", 0, new[] { defaultItem, desertItem });
                var offlineCloud = new WorldCustomizationCloudState(
                    CloudSyncState.Offline,
                    snapshot,
                    hasAuthoritativeSnapshot: true,
                    needsSync: true,
                    requiredGameCenterRevision: 0,
                    errorCode: null);

                var selectedView = _mapper.Map(localCatalog, offlineCloud, "desert_oasis", 1, false, preferLocalAppliedSelection: true);
                Assert.That(selectedView.CurrentItem.IsSelected, Is.True);
                Assert.That(selectedView.CurrentItem.CanSelect, Is.False);

                var classicView = _mapper.Map(localCatalog, offlineCloud, "desert_oasis", 0, false, preferLocalAppliedSelection: true);
                Assert.That(classicView.CurrentItem.IsSelected, Is.False);
                Assert.That(classicView.CurrentItem.CanSelect, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(localCatalog);
            }
        }
    }
}
