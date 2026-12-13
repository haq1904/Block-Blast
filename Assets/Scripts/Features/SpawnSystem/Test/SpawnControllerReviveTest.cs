using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.SpawnSystem.Test
{
    [TestFixture]
    public sealed class SpawnControllerReviveTest
    {
        private GameObject _go;
        private SpawnController _spawnController;
        private FakeGrid _grid;
        private FakeBlockService _blockService;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("SpawnControllerReviveTest");
            _grid = new FakeGrid();
            ServiceLocator.Register<IGridService>(_grid);

            _blockService = new FakeBlockService();
            ServiceLocator.Register<IBlockService>(_blockService);

            _spawnController = _go.AddComponent<SpawnController>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.DestroyImmediate(_go);
            }
            ServiceLocator.Unregister<IGridService>();
            ServiceLocator.Unregister<IBlockService>();
            ServiceLocator.Unregister<ISpawnService>();
            ServiceLocator.Unregister<IThemeRotationService>();
            ServiceLocator.Unregister<IScoreService>();
        }

        [Test]
        public void TryReviveWithPlayableBatch_ReplacesTray_DespawnsOld_SpawnsNew_DoesNotTriggerGameOver()
        {
            bool gameOverEmitted = false;
            _spawnController.OnNoMovesLeft += () => gameOverEmitted = true;

            bool batchSpawnedEmitted = false;
            BlockModel[] spawnedBatch = null;
            _spawnController.OnBatchSpawned += (batch, pos) =>
            {
                batchSpawnedEmitted = true;
                spawnedBatch = batch;
            };

            bool success = _spawnController.TryReviveWithPlayableBatch();

            Assert.IsTrue(success, "Revive should succeed on open grid");
            Assert.IsFalse(gameOverEmitted, "Revive batch must not trigger Game Over");
            Assert.IsTrue(batchSpawnedEmitted, "Revive must broadcast OnBatchSpawned");
            Assert.AreEqual(1, _blockService.DespawnAllCallCount, "Revive must despawn old blocked tray");
            Assert.AreEqual(1, _blockService.SpawnBatchCallCount, "Revive must spawn new batch in block service");
            Assert.IsNotNull(spawnedBatch);
            Assert.AreEqual(3, spawnedBatch.Length);
            Assert.IsFalse(_spawnController.Model.IsTrayEmpty(), "Tray must contain the revived batch");
        }

        [Test]
        public void ApplyNewThemeToTray_WhenLastBlockEmptiesTray_SpawnsNewBatchWithoutReskinAnimation()
        {
            var scoreService = new FakeScoreService();
            var themeService = new FakeThemeRotationService { IsRotationPending = true };
            ServiceLocator.Register<IScoreService>(scoreService);
            ServiceLocator.Register<IThemeRotationService>(themeService);

            var nextTheme = ScriptableObject.CreateInstance<BlockTypeSO>();
            nextTheme.typeId = "candy_theme";
            nextTheme.variants = new[] { new BlockVariantData { variantId = 0 } };
            nextTheme.randomCellRotationY = false;

            try
            {
                Assert.IsTrue(_spawnController.TryReviveWithPlayableBatch());
                int baselineSpawnCount = _blockService.SpawnBatchCallCount;

                // Simulate all 3 tray slots placed -> last placement empties tray while theme rotation is pending
                _spawnController.MarkSlotEmpty(0);
                _spawnController.MarkSlotEmpty(1);
                _spawnController.MarkSlotEmpty(2);

                Assert.AreEqual(3, themeService.CommitCallCount, "MarkSlotEmpty should commit pending theme rotation.");

                bool completed = false;
                _spawnController.ApplyNewThemeToTray(nextTheme, transition: null, onCompleted: () => completed = true);

                Assert.IsTrue(completed, "Deferred new-theme spawn must invoke onCompleted immediately.");
                Assert.AreEqual(baselineSpawnCount + 1, _blockService.SpawnBatchCallCount, "Empty tray must spawn fresh batch with normal SpawnBatch entrance.");
                Assert.AreEqual(0, _blockService.ReskinActiveBlocksCallCount, "Newly spawned batch must NOT run tray theme-change reskin animation.");
                for (int i = 0; i < 3; i++)
                {
                    Assert.IsNotNull(_spawnController.Model.CurrentBatch[i]);
                    Assert.AreEqual("candy_theme", _spawnController.Model.CurrentBatch[i].BlockTypeId);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(nextTheme);
            }
        }

        [Test]
        public void ApplyNewThemeToTray_WhenTrayStillHasBlocks_ReskinsExistingBlocksOnly()
        {
            var themeService = new FakeThemeRotationService { IsRotationPending = true };
            ServiceLocator.Register<IThemeRotationService>(themeService);

            var nextTheme = ScriptableObject.CreateInstance<BlockTypeSO>();
            nextTheme.typeId = "harbor_theme";
            nextTheme.variants = new[] { new BlockVariantData { variantId = 0 } };
            nextTheme.randomCellRotationY = false;

            try
            {
                Assert.IsTrue(_spawnController.TryReviveWithPlayableBatch());
                int baselineSpawnCount = _blockService.SpawnBatchCallCount;

                // Only 1 slot placed -> 2 blocks remain on tray
                _spawnController.MarkSlotEmpty(0);

                bool completed = false;
                _spawnController.ApplyNewThemeToTray(nextTheme, transition: null, onCompleted: () => completed = true);

                Assert.IsTrue(completed);
                Assert.AreEqual(baselineSpawnCount, _blockService.SpawnBatchCallCount, "Remaining tray blocks must NOT trigger SpawnBatch.");
                Assert.AreEqual(1, _blockService.ReskinActiveBlocksCallCount, "Remaining tray blocks must trigger ReskinActiveBlocks.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(nextTheme);
            }
        }

        private sealed class FakeGrid : IGridService
        {
            public int GridWidth => 8;
            public int GridHeight => 8;
            public int OccupiedCellCount => 0;
            public float OccupancyRatio => 0f;

#pragma warning disable CS0067
            public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
            public event Action<List<CellPlacementData>> OnBlockPlaced;
            public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
            public event Action<List<int>, List<int>> OnPreviewLinesToClear;
            public event Action<int, int, bool> OnPlacementResolved;
#pragma warning restore CS0067

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => Vector3.zero;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }

            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;

            public bool CanPlaceBlocks(List<Vector2Int> gridPositions)
            {
                foreach (var pos in gridPositions)
                {
                    if (pos.x < 0 || pos.x >= 8 || pos.y < 0 || pos.y >= 8) return false;
                }
                return true;
            }

            public bool IsCellOccupied(int col, int row) => false;
        }

        private sealed class FakeBlockService : IBlockService
        {
            public int DespawnAllCallCount { get; private set; }
            public int SpawnBatchCallCount { get; private set; }
            public int ReskinActiveBlocksCallCount { get; private set; }

            public BlockTypeSO CurrentBlockType => null;
            public BlockTypeDatabaseSO Database => null;

#pragma warning disable CS0067
            public event Action<BlockTypeSO> OnBlockTypeChanged;
#pragma warning restore CS0067

            public void SpawnBatch(BlockModel[] batch, Vector3[] trayPositions)
            {
                SpawnBatchCallCount++;
            }

            public void DespawnAll()
            {
                DespawnAllCallCount++;
            }

            public void ReskinActiveBlocks(BlockModel[] updatedBatch, ThemeTransitionSO transition, Action onCompleted = null)
            {
                ReskinActiveBlocksCallCount++;
                onCompleted?.Invoke();
            }

            public void DespawnBlock(int slotIndex) { }
            public BlockController GetBlock(int slotIndex) => null;
            public bool HasActiveBlocks => false;
            public void SetBlockType(string typeId) { }
            public void SetBlockType(BlockTypeSO newType) { }
            public GameObject GetCellPrefab(int variantId) => null;
            public int GetRandomVariantId() => 0;
            public bool TryAcquireDragLock(BlockController requester, int pointerId) => true;
            public void ReleaseDragLock(BlockController requester) { }
            public bool IsAnyBlockDragging => false;
            public BlockController CurrentDraggingBlock => null;
        }

        private sealed class FakeThemeRotationService : IThemeRotationService
        {
            public bool IsRotationPending { get; set; }
            public int RotationCount => 0;
            public int CommitCallCount { get; private set; }

#pragma warning disable CS0067
            public event Action<ThemeRotatedEvent> OnThemeRotated;
#pragma warning restore CS0067

            public void CommitPendingAfterPlacement()
            {
                CommitCallCount++;
            }
        }

        private sealed class FakeScoreService : IScoreService
        {
            public int CurrentScore => 0;
            public int HighScore => 0;
            public int RunStartHighScore => 0;
            public int CurrentCombo => 0;
            public int MaxCombo => 0;
            public bool IsPrewarmed => true;
            public int TurnsRemaining => 0;

#pragma warning disable CS0067
            public event Action<int, int> OnScoreChanged;
            public event Action<int> OnComboChanged;
            public event Action<int> OnHighScoreChanged;
#pragma warning restore CS0067

            public void ResetScore() { }
        }
    }
}
