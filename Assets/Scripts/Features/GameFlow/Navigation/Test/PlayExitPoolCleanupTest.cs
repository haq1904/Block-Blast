using System;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class PlayExitPoolCleanupTest
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
            DOTween.KillAll();
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.KillAll();
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            ServiceLocator.ClearAll();
        }

        [Test]
        public void ReturnAllActiveToPool_GameObjectAndParticleSystem_ReclaimsMatchingTypeAndLeavesSoundFX()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject goPrefab = CreateTrackedPrefab("GoPrefab");
            GameObject psPrefab = CreateTrackedPrefab("PsPrefab");
            psPrefab.AddComponent<ParticleSystem>();
            GameObject sfxPrefab = CreateTrackedPrefab("SfxPrefab");

            GameObject goClone = pool.SpawnObject(goPrefab, Vector3.zero, Quaternion.identity, PoolType.GameObject);
            GameObject psClone = pool.SpawnObject(psPrefab, Vector3.zero, Quaternion.identity, PoolType.ParticleSystem);
            GameObject sfxClone = pool.SpawnObject(sfxPrefab, Vector3.zero, Quaternion.identity, PoolType.SoundFX);

            pool.ReturnAllActiveToPool(PoolType.GameObject);

            Assert.IsFalse(goClone.activeSelf, "GameObject pool clone must be reclaimed.");
            Assert.IsTrue(psClone.activeSelf, "ParticleSystem clone must not be affected by GameObject sweep.");
            Assert.IsTrue(sfxClone.activeSelf, "SoundFX clone must not be affected by GameObject sweep.");

            pool.ReturnAllActiveToPool(PoolType.ParticleSystem);

            Assert.IsFalse(psClone.activeSelf, "ParticleSystem pool clone must be reclaimed.");
            Assert.IsTrue(sfxClone.activeSelf, "SoundFX clone must remain active when sweeping GameObject/ParticleSystem.");
        }

        [Test]
        public void ReturnAllActiveToPool_KillsTweensResetsTransformAndAllowsCleanRespawn()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject prefab = CreateTrackedPrefab("TweenPrefab");

            GameObject clone = pool.SpawnObject(prefab, Vector3.one, Quaternion.identity, PoolType.GameObject);
            clone.transform.localScale = new Vector3(2f, 0.5f, 2f);
            clone.transform.localRotation = Quaternion.Euler(15f, 45f, 30f);
            clone.transform.DOScale(Vector3.one * 3f, 2f);

            Assert.IsTrue(DOTween.IsTweening(clone.transform));

            pool.ReturnAllActiveToPool(PoolType.GameObject);

            Assert.IsFalse(clone.activeSelf);
            Assert.IsFalse(DOTween.IsTweening(clone.transform), "Bulk pool reclaim must kill active DOTween tweens.");
            Assert.AreEqual(Vector3.one, clone.transform.localScale, "Bulk pool reclaim must restore localScale.");
            Assert.AreEqual(Quaternion.identity, clone.transform.localRotation, "Bulk pool reclaim must restore localRotation.");

            GameObject respawned = pool.SpawnObject(prefab, Vector3.zero, Quaternion.identity, PoolType.GameObject);
            Assert.AreSame(clone, respawned, "Reclaimed clone must be cleanly reused on next SpawnObject.");
            Assert.IsTrue(respawned.activeSelf);
        }

        [Test]
        public void ReturnAllActiveToPool_NestedChildAndParentPooledObjects_ReclaimsBothCleanly()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject parentPrefab = CreateTrackedPrefab("ParentPrefab");
            GameObject childPrefab = CreateTrackedPrefab("ChildPrefab");

            GameObject parentClone = pool.SpawnObject(parentPrefab, Vector3.zero, Quaternion.identity, PoolType.GameObject);
            GameObject childClone = pool.SpawnObject(childPrefab, Vector3.zero, Quaternion.identity, PoolType.GameObject);
            childClone.transform.SetParent(parentClone.transform, false);

            Assert.DoesNotThrow(() => pool.ReturnAllActiveToPool(PoolType.GameObject));
            Assert.IsFalse(parentClone.activeSelf);
            Assert.IsFalse(childClone.activeSelf);
            Assert.AreSame(parentClone.transform.parent, childClone.transform.parent, "Nested child must be reparented back to pool holder.");
        }

        [Test]
        public void ReturnAllActiveToPool_WithDestroyedClone_DoesNotThrow()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject prefab = CreateTrackedPrefab("DestroyTestPrefab");

            GameObject clone1 = pool.SpawnObject(prefab, Vector3.zero, Quaternion.identity, PoolType.GameObject);
            GameObject clone2 = pool.SpawnObject(prefab, Vector3.right, Quaternion.identity, PoolType.GameObject);

            UnityEngine.Object.DestroyImmediate(clone1);

            Assert.DoesNotThrow(() => pool.ReturnAllActiveToPool(PoolType.GameObject));
            Assert.IsFalse(clone2.activeSelf);
        }

        [Test]
        public void BlockManager_OnDisable_DespawnsAllBlocksAndChildCellsWithoutErrors()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject cellPrefab = CreateTrackedPrefab("CellPrefab");
            BlockTypeSO blockType = CreateBlockTypeWithCell(cellPrefab);

            GameObject blockPrefabGo = CreateTrackedPrefab("BlockPrefab");
            BlockController blockPrefabCtrl = blockPrefabGo.AddComponent<BlockController>();
            blockPrefabGo.AddComponent<BlockView>();
            blockPrefabGo.SetActive(false);

            GameObject managerGo = CreateTrackedGameObject("BlockManager");
            BlockManager manager = managerGo.AddComponent<BlockManager>();
            SetPrivateField(manager, "blockPrefab", blockPrefabCtrl);
            InvokePrivateMethod(manager, "Awake");
            manager.SetBlockType(blockType);
            InvokePrivateMethod(manager, "Start");

            // Pre-warm one pooled block and invoke Awake on it (EditMode does not auto-invoke Awake on Instantiate)
            BlockController prewarmed = pool.SpawnObject(blockPrefabCtrl, Vector3.zero, Quaternion.identity);
            InvokePrivateMethod(prewarmed, "Awake");
            InvokePrivateMethod(prewarmed.GetComponent<BlockView>(), "Awake");
            pool.ReturnObjectToPool(prewarmed.gameObject);

            var batch = new[]
            {
                new BlockModel(new List<(int x, int y)> { (0, 0), (1, 0) }, blockType.typeId, new[] { 0, 0 }, new[] { 0, 0 }),
                null,
                null
            };
            var positions = new[] { Vector3.zero, Vector3.right, Vector3.left };

            manager.SpawnBatch(batch, positions);

            BlockController spawnedBlock = manager.GetBlock(0);
            Assert.IsNotNull(spawnedBlock);
            Assert.IsTrue(spawnedBlock.gameObject.activeSelf);

            Transform poolGameObjectsHolder = pool.transform.Find("Object Pools/Game objects");
            Assert.IsNotNull(poolGameObjectsHolder);

            // Count active cell clones parented under the spawned block pivots
            int activeChildCellsBefore = 0;
            for (int i = 0; i < spawnedBlock.transform.childCount; i++)
            {
                Transform pivot = spawnedBlock.transform.GetChild(i);
                for (int c = 0; c < pivot.childCount; c++)
                {
                    if (pivot.GetChild(c).gameObject.activeSelf) activeChildCellsBefore++;
                }
            }
            Assert.AreEqual(2, activeChildCellsBefore, "Expected 2 active pooled cells under spawned shape pivots.");

            // Invoking BlockManager.OnDisable simulates PlayScene unload (must release cells before deactivating block)
            Assert.DoesNotThrow(() => InvokePrivateMethod(manager, "OnDisable"));

            Assert.IsFalse(spawnedBlock.gameObject.activeSelf, "Spawned tray block must be returned to pool on BlockManager disable.");
            Assert.IsFalse(manager.HasActiveBlocks, "Active block slots must be cleared.");

            int activeInPoolAfter = 0;
            for (int i = 0; i < poolGameObjectsHolder.childCount; i++)
            {
                if (poolGameObjectsHolder.GetChild(i).gameObject.activeSelf) activeInPoolAfter++;
            }
            Assert.AreEqual(0, activeInPoolAfter, "All pooled blocks and cell cubes must be inactive after BlockManager disable.");
        }

        [Test]
        public void BlockController_ReusedAfterGridAndBlockServiceDestroyed_RebindsLiveServicesOnEnable()
        {
            CreatePoolManager();

            GameObject grid1Go = CreateTrackedGameObject("Grid1");
            FakeGridServiceBehaviour grid1 = grid1Go.AddComponent<FakeGridServiceBehaviour>();
            ServiceLocator.Register<IGridService>(grid1);

            GameObject manager1Go = CreateTrackedGameObject("BlockManager1");
            BlockManager manager1 = manager1Go.AddComponent<BlockManager>();
            InvokePrivateMethod(manager1, "Awake");

            GameObject blockGo = CreateTrackedGameObject("PooledBlock");
            BlockController block = blockGo.AddComponent<BlockController>();
            InvokePrivateMethod(block, "Awake");
            InvokePrivateMethod(block, "OnEnable");
            block.Setup(new BlockModel(new List<(int x, int y)> { (0, 0) }), Vector3.zero, 0);

            // Return block to pool and destroy first PlayScene's services
            block.PrepareForPoolReturn();
            InvokePrivateMethod(block, "OnDisable");
            blockGo.SetActive(false);
            ServiceLocator.Unregister<IGridService>(grid1);
            InvokePrivateMethod(manager1, "OnDestroy");
            UnityEngine.Object.DestroyImmediate(grid1Go);
            UnityEngine.Object.DestroyImmediate(manager1Go);

            // Second PlayScene registers fresh services
            GameObject grid2Go = CreateTrackedGameObject("Grid2");
            FakeGridServiceBehaviour grid2 = grid2Go.AddComponent<FakeGridServiceBehaviour>();
            ServiceLocator.Register<IGridService>(grid2);

            GameObject manager2Go = CreateTrackedGameObject("BlockManager2");
            BlockManager manager2 = manager2Go.AddComponent<BlockManager>();
            InvokePrivateMethod(manager2, "Awake");

            // Reuse the same pooled BlockController in match #2
            blockGo.SetActive(true);
            InvokePrivateMethod(block, "OnEnable");
            block.Setup(new BlockModel(new List<(int x, int y)> { (0, 0) }), Vector3.zero, 0);

            MethodInfo resolveGrid = typeof(BlockController).GetMethod("ResolveGridService", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo resolveBlock = typeof(BlockController).GetMethod("ResolveBlockService", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.AreSame(grid2, resolveGrid.Invoke(block, null), "Reused BlockController must resolve the new live IGridService.");
            Assert.AreSame(manager2, resolveBlock.Invoke(block, null), "Reused BlockController must resolve the new live IBlockService.");
        }

        [Test]
        public void GridView_OnDisable_ReturnsAllPlacedVisualGridCellsToPool()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject cellPrefab = CreateTrackedPrefab("GridCellPrefab");
            BlockTypeSO blockType = CreateBlockTypeWithCell(cellPrefab);

            GameObject gridServiceGo = CreateTrackedGameObject("FakeGridService");
            FakeGridServiceBehaviour fakeGrid = gridServiceGo.AddComponent<FakeGridServiceBehaviour>();
            ServiceLocator.Register<IGridService>(fakeGrid);

            GameObject blockManagerGo = CreateTrackedGameObject("BlockManager");
            BlockManager blockManager = blockManagerGo.AddComponent<BlockManager>();
            InvokePrivateMethod(blockManager, "Awake");
            blockManager.SetBlockType(blockType);

            GameObject gridViewGo = CreateTrackedGameObject("GridView");
            GridView gridView = gridViewGo.AddComponent<GridView>();
            InvokePrivateMethod(gridView, "Start");

            var placements = new List<CellPlacementData>
            {
                new CellPlacementData(new Vector2Int(0, 0), blockType.typeId, 0, 0),
                new CellPlacementData(new Vector2Int(3, 4), blockType.typeId, 0, 90),
                new CellPlacementData(new Vector2Int(7, 7), blockType.typeId, 0, 180)
            };
            fakeGrid.RaiseBlockPlaced(placements);

            Transform poolGameObjectsHolder = pool.transform.Find("Object Pools/Game objects");
            Assert.AreEqual(3, CountActiveChildren(poolGameObjectsHolder), "Expected 3 active placed visual blocks on board.");

            InvokePrivateMethod(gridView, "OnDisable");

            Assert.AreEqual(0, CountActiveChildren(poolGameObjectsHolder), "GridView.OnDisable must return all visualGrid blocks to pool.");
        }

        [Test]
        public void GridView_HandleBoardInitialized_ClearsPreviousVisualCellsBeforeRenderingNewBoard()
        {
            ObjectPoolingManager pool = CreatePoolManager();
            GameObject cellPrefab = CreateTrackedPrefab("GridInitCellPrefab");
            BlockTypeSO blockType = CreateBlockTypeWithCell(cellPrefab);

            GameObject gridServiceGo = CreateTrackedGameObject("FakeGridServiceInit");
            FakeGridServiceBehaviour fakeGrid = gridServiceGo.AddComponent<FakeGridServiceBehaviour>();
            ServiceLocator.Register<IGridService>(fakeGrid);

            GameObject blockManagerGo = CreateTrackedGameObject("BlockManagerInit");
            BlockManager blockManager = blockManagerGo.AddComponent<BlockManager>();
            InvokePrivateMethod(blockManager, "Awake");
            blockManager.SetBlockType(blockType);

            GameObject gridViewGo = CreateTrackedGameObject("GridViewInit");
            GridView gridView = gridViewGo.AddComponent<GridView>();
            InvokePrivateMethod(gridView, "Start");

            fakeGrid.RaiseBoardInitialized(new List<CellPlacementData>
            {
                new CellPlacementData(new Vector2Int(0, 0), blockType.typeId, 0, 0),
                new CellPlacementData(new Vector2Int(1, 0), blockType.typeId, 0, 0)
            });

            Transform poolGameObjectsHolder = pool.transform.Find("Object Pools/Game objects");
            Assert.AreEqual(2, CountActiveChildren(poolGameObjectsHolder));

            fakeGrid.RaiseBoardInitialized(new List<CellPlacementData>
            {
                new CellPlacementData(new Vector2Int(2, 2), blockType.typeId, 0, 0)
            });

            Assert.AreEqual(1, CountActiveChildren(poolGameObjectsHolder), "Re-initializing board must clear prior visual cells first.");
        }

        private ObjectPoolingManager CreatePoolManager()
        {
            GameObject go = CreateTrackedGameObject("TestPoolManager");
            ObjectPoolingManager pool = go.AddComponent<ObjectPoolingManager>();
            InvokePrivateMethod(pool, "Awake");
            return pool;
        }

        private GameObject CreateTrackedGameObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private GameObject CreateTrackedPrefab(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            _createdObjects.Add(go);
            return go;
        }

        private BlockTypeSO CreateBlockTypeWithCell(GameObject cellPrefab)
        {
            BlockTypeSO type = ScriptableObject.CreateInstance<BlockTypeSO>();
            type.typeId = "test_type";
            type.variants = new[] { new BlockVariantData(0, cellPrefab) };
            _createdObjects.Add(type);
            return type;
        }

        private static int CountActiveChildren(Transform parent)
        {
            if (parent == null) return 0;
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).gameObject.activeSelf) count++;
            }
            return count;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing private field '{fieldName}' on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokePrivateMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Missing private method '{methodName}' on {target.GetType().Name}.");
            method.Invoke(target, null);
        }

        private sealed class FakeGridServiceBehaviour : MonoBehaviour, IGridService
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
            public event Action<List<CellPlacementData>> OnBoardInitialized;
            public event Action<Vector2Int> OnCellReleased;
#pragma warning restore CS0067

            public void RaiseBlockPlaced(List<CellPlacementData> cells) => OnBlockPlaced?.Invoke(cells);
            public void RaiseBoardInitialized(List<CellPlacementData> cells) => OnBoardInitialized?.Invoke(cells);

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) =>
                new Vector2Int(Mathf.RoundToInt(worldPos.x), Mathf.RoundToInt(worldPos.z));

            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) =>
                new Vector3(gridPos.x, -1f, gridPos.y);

            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
            public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
            public bool IsCellOccupied(int col, int row) => false;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }
            public bool IsGameOver(List<List<(int x, int y)>> shapes) => false;
            public bool CanPlaceShapeAnywhere(List<(int x, int y)> shapeOffsets) => true;
            public List<PlacementEdgeData> GetExposedEdges(List<CellPlacementData> placedCells) => new List<PlacementEdgeData>();
            public Vector3 GetWorldCenter(List<Vector2Int> gridPositions) => Vector3.zero;
        }
    }
}
