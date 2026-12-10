using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class BoardIdleSystemTest
{
    private sealed class TestGridService : IGridService
    {
        private readonly GridModel _model = new GridModel(8, 8);
        private readonly GridAdjacentPair[] _pairScratch = new GridAdjacentPair[112];

        public GridModel Model => _model;
        public int GridWidth => _model.Cols;
        public int GridHeight => _model.Rows;
        public int OccupiedCellCount => _model.GetOccupiedCount();
        public float OccupancyRatio => OccupiedCellCount / 64f;
        public bool IsInStress { get; set; }

#pragma warning disable CS0067
        public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
        public event Action<List<CellPlacementData>> OnBlockPlaced;
        public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
        public event Action<List<int>, List<int>> OnPreviewLinesToClear;
        public event Action<int, int, bool> OnPlacementResolved;
#pragma warning restore CS0067

        public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) =>
            new Vector2Int(Mathf.RoundToInt(worldPos.x + 3.5f), Mathf.RoundToInt(worldPos.z - 1.5f));

        public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) =>
            new Vector3(gridPos.x - 3.5f, -1f, gridPos.y + 1.5f);

        public bool CanPlaceBlocks(List<CellPlacementData> cells) => false;
        public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => false;
        public bool IsCellOccupied(int col, int row) => _model.IsOccupied(col, row);
        public void RequestPreview(List<CellPlacementData> cells) { }
        public void RequestPreview(List<Vector2Int> gridPositions) { }
        public void PlaceBlocks(List<CellPlacementData> cells) { }
        public void PlaceBlocks(List<Vector2Int> gridPositions) { }

        public int GetIdleCandidateCells(Vector2Int[] buffer) => _model.CollectOccupiedNonClearingCells(buffer);

        public int GetIdleAdjacentPairs(BoardAdjacentWorldPair[] buffer)
        {
            int count = _model.CollectOccupiedAdjacentPairs(_pairScratch);
            int writeCount = Mathf.Min(count, buffer.Length);
            for (int i = 0; i < writeCount; i++)
            {
                GridAdjacentPair pair = _pairScratch[i];
                buffer[i] = new BoardAdjacentWorldPair(
                    pair.CellA,
                    pair.CellB,
                    GetWorldPositionFromGrid(pair.CellA),
                    GetWorldPositionFromGrid(pair.CellB));
            }
            return writeCount;
        }
    }

    private sealed class TestBlockService : IBlockService
    {
        public BlockTypeSO CurrentBlockType { get; set; }
        public BlockTypeDatabaseSO Database => null;
        public bool HasActiveBlocks => false;
        public bool IsAnyBlockDragging { get; set; }
        public BlockController CurrentDraggingBlock => null;
        public bool HasDragWorldPos { get; set; }
        public Vector3 DragWorldPos { get; set; }

#pragma warning disable CS0067
        public event Action<BlockTypeSO> OnBlockTypeChanged;
#pragma warning restore CS0067

        public void SpawnBatch(BlockModel[] batch, Vector3[] trayPositions) { }
        public void DespawnAll() { }
        public void DespawnBlock(int slotIndex) { }
        public BlockController GetBlock(int slotIndex) => null;
        public void SetBlockType(string typeId) { }
        public void SetBlockType(BlockTypeSO newType) => CurrentBlockType = newType;
        public GameObject GetCellPrefab(int variantId) => null;
        public int GetRandomVariantId() => 0;
        public bool TryAcquireDragLock(BlockController requester, int pointerId) => true;
        public void ReleaseDragLock(BlockController requester) { }

        public bool TryGetCurrentDragWorldPosition(out Vector3 dragWorldPos)
        {
            dragWorldPos = DragWorldPos;
            return IsAnyBlockDragging && HasDragWorldPos;
        }
    }

    private static GameObject CreatePetCell(string name, Vector3 worldPos, Quaternion rootRot, out Transform pivot)
    {
        var root = new GameObject(name);
        root.transform.SetPositionAndRotation(worldPos, rootRot);
        var pivotGo = new GameObject(BoardIdleAnimationSO.AnimationPivotName);
        pivotGo.transform.SetParent(root.transform, false);
        pivotGo.transform.localPosition = new Vector3(0f, 0.475f, 0f);
        pivotGo.transform.localRotation = Quaternion.identity;
        pivotGo.transform.localScale = Vector3.one;
        pivot = pivotGo.transform;
        return root;
    }

    [Test]
    public void GridModel_CollectOccupiedCellsAndPairs_ExcludesEmptyAndClearingCells()
    {
        var model = new GridModel(8, 8);
        model.SetOccupied(1, 1, true);
        model.SetOccupied(2, 1, true);
        model.SetOccupied(1, 2, true);
        model.SetOccupied(3, 1, true);
        model.SetClearing(3, 1, true);

        var cellBuffer = new Vector2Int[64];
        int cellCount = model.CollectOccupiedNonClearingCells(cellBuffer);
        Assert.AreEqual(3, cellCount);

        var pairBuffer = new GridAdjacentPair[112];
        int pairCount = model.CollectOccupiedAdjacentPairs(pairBuffer);
        Assert.AreEqual(2, pairCount);
        Assert.AreEqual(new Vector2Int(1, 1), pairBuffer[0].CellA);
        Assert.AreEqual(new Vector2Int(2, 1), pairBuffer[0].CellB);
        Assert.AreEqual(new Vector2Int(1, 1), pairBuffer[1].CellA);
        Assert.AreEqual(new Vector2Int(1, 2), pairBuffer[1].CellB);
    }

    [Test]
    public void ResolveRig_UsesAnimationPivotWhenPresent_AndPreservesRootRotationWhenAbsent()
    {
        GameObject petRoot = CreatePetCell("PetCell", Vector3.zero, Quaternion.Euler(0f, 90f, 0f), out Transform petPivot);
        var crateRoot = new GameObject("CrateCell");
        Quaternion crateRot = Quaternion.Euler(0f, 180f, 0f);
        crateRoot.transform.localRotation = crateRot;

        try
        {
            BoardIdleCellRig petRig = BoardIdleAnimationSO.ResolveRig(new Vector2Int(0, 0), petRoot.transform, true);
            Assert.IsTrue(petRig.hasSeparatePivot);
            Assert.AreSame(petPivot, petRig.target);
            Assert.AreEqual(new Vector3(0f, 0.475f, 0f), petRig.restLocalPosition);

            petPivot.localRotation = Quaternion.Euler(15f, 20f, 0f);
            petPivot.localScale = new Vector3(1.2f, 0.8f, 1.2f);
            BoardIdleAnimationSO.KillAndRestore(petRig);
            Assert.Less(Quaternion.Angle(Quaternion.identity, petPivot.localRotation), 0.01f);
            Assert.AreEqual(Vector3.one, petPivot.localScale);

            BoardIdleCellRig crateRig = BoardIdleAnimationSO.ResolveRig(new Vector2Int(1, 0), crateRoot.transform, true);
            Assert.IsFalse(crateRig.hasSeparatePivot);
            Assert.AreSame(crateRoot.transform, crateRig.target);
            Assert.Less(Quaternion.Angle(crateRot, crateRig.restLocalRotation), 0.01f);

            crateRoot.transform.localRotation = Quaternion.Euler(10f, 10f, 10f);
            BoardIdleAnimationSO.KillAndRestore(crateRig);
            Assert.Less(Quaternion.Angle(crateRot, crateRoot.transform.localRotation), 0.01f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(petRoot);
            UnityEngine.Object.DestroyImmediate(crateRoot);
        }
    }

    [Test]
    public void BoardIdleProfile_PickWeighted_RespectsWeightsAndSkipsZeroOrNull()
    {
        var animA = ScriptableObject.CreateInstance<PeekLookBoardIdleSO>();
        var animB = ScriptableObject.CreateInstance<TinyHopBoardIdleSO>();
        try
        {
            var pool = new[]
            {
                new WeightedBoardIdleEntry { label = "zero", animation = animA, weight = 0 },
                new WeightedBoardIdleEntry { label = "nullAnim", animation = null, weight = 100 },
                new WeightedBoardIdleEntry { label = "validB", animation = animB, weight = 100 }
            };

            for (int i = 0; i < 40; i++)
            {
                Assert.AreSame(animB, BoardIdleProfileSO.PickWeighted(pool));
            }

            var disabledPool = new[]
            {
                new WeightedBoardIdleEntry { animation = animA, weight = 0 },
                new WeightedBoardIdleEntry { animation = null, weight = 50 }
            };
            Assert.IsNull(BoardIdleProfileSO.PickWeighted(disabledPool));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(animA);
            UnityEngine.Object.DestroyImmediate(animB);
        }
    }

    [Test]
    public void BlockManager_DragWorldPosition_TracksOnlyLockHolderAndClearsOnRelease()
    {
        var managerGo = new GameObject("BlockManagerTest");
        var blockAGo = new GameObject("BlockA");
        var blockBGo = new GameObject("BlockB");
        try
        {
            var manager = managerGo.AddComponent<BlockManager>();
            var blockA = blockAGo.AddComponent<BlockController>();
            var blockB = blockBGo.AddComponent<BlockController>();

            manager.NotifyDragPositionChanged(blockA, new Vector3(1f, 1f, 4f));
            Assert.IsFalse(manager.TryGetCurrentDragWorldPosition(out _));

            Assert.IsTrue(manager.TryAcquireDragLock(blockA, 1));
            manager.NotifyDragPositionChanged(blockB, new Vector3(9f, 1f, 9f));
            Assert.IsFalse(manager.TryGetCurrentDragWorldPosition(out _));

            Vector3 expected = new Vector3(2.5f, 1f, 5.5f);
            manager.NotifyDragPositionChanged(blockA, expected);
            Assert.IsTrue(manager.TryGetCurrentDragWorldPosition(out Vector3 actual));
            Assert.AreEqual(expected, actual);

            manager.ReleaseDragLock(blockA);
            Assert.IsFalse(manager.TryGetCurrentDragWorldPosition(out _));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(blockAGo);
            UnityEngine.Object.DestroyImmediate(blockBGo);
            UnityEngine.Object.DestroyImmediate(managerGo);
        }
    }

    [Test]
    public void GridIdleAnimator_MicroFidget_TwinGlance_LazyWave_AndPreClearPreemption_RestoresCanonicalPose()
    {
        var host = new GameObject("IdleHost");
        var profile = ScriptableObject.CreateInstance<BoardIdleProfileSO>();
        var peek = ScriptableObject.CreateInstance<PeekLookBoardIdleSO>();
        var twin = ScriptableObject.CreateInstance<TwinGlanceBoardIdleSO>();
        var wave = ScriptableObject.CreateInstance<LazyWaveBoardIdleSO>();
        GameObject cellA = CreatePetCell("CellA", new Vector3(-1.5f, -1f, 3.5f), Quaternion.identity, out Transform pivotA);
        GameObject cellB = CreatePetCell("CellB", new Vector3(-0.5f, -1f, 3.5f), Quaternion.identity, out Transform pivotB);

        try
        {
            profile.postPlacementLockDuration = 0.2f;
            profile.perCellCooldown = 0f;
            profile.microFidgetPool = new[] { new WeightedBoardIdleEntry { animation = peek, weight = 100 } };
            profile.twinGlanceAnimation = twin;
            profile.lazyWaveAnimation = wave;

            var gridSvc = new TestGridService();
            gridSvc.Model.SetOccupied(2, 2, true);
            gridSvc.Model.SetOccupied(3, 2, true);
            var blockSvc = new TestBlockService();

            var animator = host.AddComponent<GridIdleAnimator>();
            animator.Initialize(gridSvc, blockSvc);
            animator.SetProfile(profile);
            animator.SetTestTime(0f);

            animator.RegisterCell(new Vector2Int(2, 2), cellA, isInitialBoard: false);
            animator.RegisterCell(new Vector2Int(3, 2), cellB, isInitialBoard: false);
            Assert.IsFalse(animator.TriggerMicroFidgetStepForTest());

            animator.SetTestTime(2.0f);
            Assert.IsTrue(animator.TriggerTwinGlanceStepForTest());

            animator.SetPreClearLocked(new Vector2Int(2, 2), true);
            animator.UnregisterCell(new Vector2Int(3, 2));
            Assert.Less(Quaternion.Angle(Quaternion.identity, pivotA.localRotation), 0.01f);
            Assert.AreEqual(new Vector3(0f, 0.475f, 0f), pivotA.localPosition);
            Assert.Less(Quaternion.Angle(Quaternion.identity, pivotB.localRotation), 0.01f);

            animator.SetPreClearLocked(new Vector2Int(2, 2), false);
            animator.RegisterCell(new Vector2Int(3, 2), cellB, isInitialBoard: false);
            animator.SetTestTime(5.0f);
            Assert.IsTrue(animator.TriggerMicroFidgetStepForTest());

            animator.SetTestTime(10.0f);
            Assert.AreEqual(2, animator.TriggerLazyWaveForTest());
            animator.ResetAll();
            Assert.AreEqual(new Vector3(0f, 0.475f, 0f), pivotA.localPosition);
            Assert.AreEqual(new Vector3(0f, 0.475f, 0f), pivotB.localPosition);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cellA);
            UnityEngine.Object.DestroyImmediate(cellB);
            UnityEngine.Object.DestroyImmediate(peek);
            UnityEngine.Object.DestroyImmediate(twin);
            UnityEngine.Object.DestroyImmediate(wave);
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void GridIdleAnimator_FollowDrag_TiltsNearbyCellsAndRestoresOnPreClearOrRelease()
    {
        var host = new GameObject("FollowDragHost");
        var profile = ScriptableObject.CreateInstance<BoardIdleProfileSO>();
        var gridSvc = new TestGridService();
        GameObject nearCell = CreatePetCell("NearPet", gridSvc.GetWorldPositionFromGrid(new Vector2Int(3, 3)), Quaternion.identity, out Transform nearPivot);
        GameObject farCell = CreatePetCell("FarPet", gridSvc.GetWorldPositionFromGrid(new Vector2Int(7, 7)), Quaternion.identity, out Transform farPivot);

        try
        {
            profile.postPlacementLockDuration = 0f;
            profile.followDrag = new FollowDragIdleSettings
            {
                enabled = true,
                requireSeparatePivot = true,
                radius = 3.0f,
                maxTiltAngle = 12f,
                followSharpness = 30f,
                returnSharpness = 30f
            };

            gridSvc.Model.SetOccupied(3, 3, true);
            gridSvc.Model.SetOccupied(7, 7, true);

            var blockSvc = new TestBlockService
            {
                IsAnyBlockDragging = true,
                HasDragWorldPos = true,
                DragWorldPos = new Vector3(0.5f, 1f, 3.5f)
            };

            var animator = host.AddComponent<GridIdleAnimator>();
            animator.Initialize(gridSvc, blockSvc);
            animator.SetProfile(profile);
            animator.SetTestTime(1f);
            animator.RegisterCell(new Vector2Int(3, 3), nearCell, isInitialBoard: false);
            animator.RegisterCell(new Vector2Int(7, 7), farCell, isInitialBoard: false);

            for (int i = 0; i < 6; i++)
            {
                animator.StepFollowDragForTest(0.05f);
            }

            Assert.Greater(Quaternion.Angle(Quaternion.identity, nearPivot.localRotation), 1.0f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, farPivot.localRotation), 0.01f);

            animator.SetPreClearLocked(new Vector2Int(3, 3), true);
            Assert.Less(Quaternion.Angle(Quaternion.identity, nearPivot.localRotation), 0.01f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(nearCell);
            UnityEngine.Object.DestroyImmediate(farCell);
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(host);
        }
    }
}
