using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

[TestFixture]
public sealed class ThemeRotationControllerTest
{
    private GameObject _holder;
    private ThemeRotationController _controller;
    private ThemeRotationProfileSO _profile;
    private BlockTypeSO _themeA;
    private BlockTypeSO _themeB;
    private FakeGridService _grid;
    private FakeBlockService _block;
    private FakeSpawnService _spawn;

    [SetUp]
    public void SetUp()
    {
        _themeA = ScriptableObject.CreateInstance<BlockTypeSO>();
        _themeA.typeId = "wood_crate";
        _themeB = ScriptableObject.CreateInstance<BlockTypeSO>();
        _themeB.typeId = "pet_animals";

        _profile = ScriptableObject.CreateInstance<ThemeRotationProfileSO>();
        _profile.enabled = true;
        _profile.avoidImmediateRepeat = true;
        _profile.entries = new[]
        {
            new ThemeRotationEntry { theme = _themeA, weight = 1 },
            new ThemeRotationEntry { theme = _themeB, weight = 1 }
        };

        _grid = new FakeGridService();
        _block = new FakeBlockService();
        _spawn = new FakeSpawnService();

        _holder = new GameObject("ThemeRotationControllerTest");
        _controller = _holder.AddComponent<ThemeRotationController>();
        _controller.InitializeForTest(_profile, _grid, _block, _spawn, _ => 0);
    }

    [TearDown]
    public void TearDown()
    {
        if (_holder != null) UnityEngine.Object.DestroyImmediate(_holder);
        if (_profile != null) UnityEngine.Object.DestroyImmediate(_profile);
        if (_themeA != null) UnityEngine.Object.DestroyImmediate(_themeA);
        if (_themeB != null) UnityEngine.Object.DestroyImmediate(_themeB);
    }

    [Test]
    public void AllClear_AfterPlacement_StartsTrayRotationImmediately_AndReleasesLockWhenTrayCompletes_ClearFirst()
    {
        _profile.startTiming = ThemeRotationStartTiming.AfterPlacement;
        _spawn.DeferCompletedCallback = true;

        int rotatedEvents = 0;
        ThemeRotatedEvent lastEvent = default;
        _controller.OnThemeRotated += evt =>
        {
            rotatedEvents++;
            lastEvent = evt;
        };

        Assert.AreSame(_themeA, _block.CurrentBlockType);
        Assert.AreEqual(0, rotatedEvents, "Initial random theme must not emit OnThemeRotated.");

        _grid.HasActiveClearVisuals = true;
        _grid.RaisePlacementResolved(tilesPlaced: 4, totalLinesCleared: 1, isAllClear: true);

        // Pending until CommitPendingAfterPlacement() runs right after MarkSlotEmpty
        Assert.IsTrue(_controller.IsRotationPending);
        Assert.IsTrue(_block.IsInteractionLocked);
        Assert.AreEqual(0, _spawn.ApplyNewThemeCallCount);

        _controller.CommitPendingAfterPlacement();

        // New theme starts rotating immediately while board clear visuals are still active
        Assert.IsFalse(_controller.IsRotationPending);
        Assert.AreSame(_themeB, _block.CurrentBlockType);
        Assert.AreEqual(1, _spawn.ApplyNewThemeCallCount);
        Assert.AreEqual(1, rotatedEvents);
        Assert.AreEqual("wood_crate", lastEvent.PreviousThemeId);
        Assert.AreEqual("pet_animals", lastEvent.NewThemeId);
        Assert.AreEqual(1, lastEvent.RotationCount);
        Assert.IsTrue(_block.IsInteractionLocked, "Must remain locked while tray transition is running.");

        // Clear visuals finish first -> still locked while tray transition is running
        _grid.HasActiveClearVisuals = false;
        _grid.RaiseClearVisualsCompleted();
        Assert.IsTrue(_block.IsInteractionLocked, "Must stay locked while tray transition is still in flight.");

        // Tray transition finishes -> lock releases
        _spawn.CompleteLastTransition();
        Assert.IsFalse(_block.IsInteractionLocked);
    }

    [Test]
    public void AllClear_AfterPlacement_ReleasesLockImmediatelyWhenTrayCompletes_EvenWhileClearVisualsRun()
    {
        _profile.startTiming = ThemeRotationStartTiming.AfterPlacement;
        _spawn.DeferCompletedCallback = true;

        _grid.HasActiveClearVisuals = true;
        _grid.RaisePlacementResolved(tilesPlaced: 4, totalLinesCleared: 1, isAllClear: true);
        _controller.CommitPendingAfterPlacement();

        Assert.IsTrue(_block.IsInteractionLocked, "Must remain locked while tray transition is still running.");

        // Tray finishes while off-screen clear visuals/sweepers are still running -> unlock immediately
        _spawn.CompleteLastTransition();
        Assert.IsFalse(_block.IsInteractionLocked, "Must unlock immediately once tray transition completes under AfterPlacement.");

        // Late clear visuals completion must remain safe and unlocked
        _grid.HasActiveClearVisuals = false;
        _grid.RaiseClearVisualsCompleted();
        Assert.IsFalse(_block.IsInteractionLocked);
    }

    [Test]
    public void AllClear_AfterClearVisuals_DefersRotationAndLocksInput_UntilClearVisualsComplete()
    {
        _profile.startTiming = ThemeRotationStartTiming.AfterClearVisuals;

        int rotatedEvents = 0;
        ThemeRotatedEvent lastEvent = default;
        _controller.OnThemeRotated += evt =>
        {
            rotatedEvents++;
            lastEvent = evt;
        };

        Assert.AreSame(_themeA, _block.CurrentBlockType);

        _grid.HasActiveClearVisuals = true;
        _grid.RaisePlacementResolved(tilesPlaced: 4, totalLinesCleared: 1, isAllClear: true);
        _controller.CommitPendingAfterPlacement();

        // Must stay on old theme and keep interaction locked while clear visuals are active
        Assert.IsTrue(_controller.IsRotationPending);
        Assert.AreSame(_themeA, _block.CurrentBlockType);
        Assert.IsTrue(_block.IsInteractionLocked);
        Assert.AreEqual(0, rotatedEvents);
        Assert.AreEqual(0, _spawn.ApplyNewThemeCallCount);

        // Complete clear visuals -> commits new theme, applies to tray, unlocks input, emits event
        _grid.HasActiveClearVisuals = false;
        _grid.RaiseClearVisualsCompleted();

        Assert.IsFalse(_controller.IsRotationPending);
        Assert.AreSame(_themeB, _block.CurrentBlockType);
        Assert.IsFalse(_block.IsInteractionLocked);
        Assert.AreEqual(1, _spawn.ApplyNewThemeCallCount);
        Assert.AreSame(_themeB, _spawn.LastAppliedTheme);
        Assert.AreEqual(1, rotatedEvents);
        Assert.AreEqual("wood_crate", lastEvent.PreviousThemeId);
        Assert.AreEqual("pet_animals", lastEvent.NewThemeId);
        Assert.AreEqual(1, lastEvent.RotationCount);
    }

    [Test]
    public void NonAllClear_DoesNotTriggerRotationOrLock()
    {
        _grid.HasActiveClearVisuals = true;
        _grid.RaisePlacementResolved(tilesPlaced: 4, totalLinesCleared: 1, isAllClear: false);

        Assert.IsFalse(_controller.IsRotationPending);
        Assert.IsFalse(_block.IsInteractionLocked);
        Assert.AreSame(_themeA, _block.CurrentBlockType);
    }

    [Test]
    public void EditorTriggerThemeRotation_SwitchesThemeLocksUntilTrayCompletesAndRejectsReentry()
    {
        _block.HasActiveBlocksFlag = true;
        _spawn.DeferCompletedCallback = true;

        bool triggered = _controller.EditorTriggerThemeRotation(null, null, out string status);

        Assert.IsTrue(triggered, status);
        StringAssert.Contains("'wood_crate' -> 'pet_animals'", status);
        Assert.AreSame(_themeB, _block.CurrentBlockType);
        Assert.IsTrue(_block.IsInteractionLocked, "Must lock interaction while test tray transition is running.");
        Assert.AreEqual(1, _spawn.ApplyNewThemeCallCount);

        bool reentered = _controller.EditorTriggerThemeRotation(null, null, out string busyStatus);
        Assert.IsFalse(reentered, "Must reject overlapping editor triggers while transition is in flight.");
        StringAssert.Contains("already in progress", busyStatus);

        _spawn.CompleteLastTransition();
        Assert.IsFalse(_block.IsInteractionLocked, "Must release interaction lock once test tray transition finishes.");
    }

    [Test]
    public void EditorTriggerThemeRotation_WhenTrayEmpty_ReturnsFalseWithoutLocking()
    {
        _block.HasActiveBlocksFlag = false;

        bool triggered = _controller.EditorTriggerThemeRotation(null, null, out string status);

        Assert.IsFalse(triggered);
        Assert.IsFalse(_block.IsInteractionLocked);
        StringAssert.Contains("no active blocks", status);
    }

    private sealed class FakeGridService : IGridService
    {
        public int GridWidth => 8;
        public int GridHeight => 8;
        public int OccupiedCellCount => 0;
        public float OccupancyRatio => 0f;
        public bool HasActiveClearVisuals { get; set; }

#pragma warning disable 0067
        public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
        public event Action<List<CellPlacementData>> OnBlockPlaced;
        public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
        public event Action<List<int>, List<int>> OnPreviewLinesToClear;
        public event Action<int, int, bool> OnPlacementResolved;
        public event Action OnClearVisualsCompleted;
#pragma warning restore 0067

        public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
        public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => Vector3.zero;
        public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
        public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
        public bool IsCellOccupied(int col, int row) => false;
        public void RequestPreview(List<CellPlacementData> cells) { }
        public void RequestPreview(List<Vector2Int> gridPositions) { }
        public void PlaceBlocks(List<CellPlacementData> cells) { }
        public void PlaceBlocks(List<Vector2Int> gridPositions) { }

        public void RaisePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
            => OnPlacementResolved?.Invoke(tilesPlaced, totalLinesCleared, isAllClear);

        public void RaiseClearVisualsCompleted()
            => OnClearVisualsCompleted?.Invoke();
    }

    private sealed class FakeBlockService : IBlockService
    {
        private int _lockCount;
        public bool HasActiveBlocksFlag { get; set; } = true;
        public BlockTypeSO CurrentBlockType { get; private set; }
        public BlockTypeDatabaseSO Database => null;
        public bool HasActiveBlocks => HasActiveBlocksFlag;
        public bool IsAnyBlockDragging => false;
        public BlockController CurrentDraggingBlock => null;
        public bool IsInteractionLocked => _lockCount > 0;

#pragma warning disable 0067
        public event Action<BlockTypeSO> OnBlockTypeChanged;
#pragma warning restore 0067

        public void SpawnBatch(BlockModel[] batch, Vector3[] trayPositions) { }
        public void DespawnAll() { }
        public void DespawnBlock(int slotIndex) { }
        public BlockController GetBlock(int slotIndex) => null;
        public void SetBlockType(string typeId) { }
        public void SetBlockType(BlockTypeSO newType)
        {
            CurrentBlockType = newType;
            OnBlockTypeChanged?.Invoke(newType);
        }
        public GameObject GetCellPrefab(int variantId) => null;
        public int GetRandomVariantId() => 0;
        public bool TryAcquireDragLock(BlockController requester, int pointerId) => !IsInteractionLocked;
        public void ReleaseDragLock(BlockController requester) { }
        public void AcquireInteractionLock() => _lockCount++;
        public void ReleaseInteractionLock()
        {
            if (_lockCount > 0) _lockCount--;
        }
    }

    private sealed class FakeSpawnService : ISpawnService
    {
        private Action _pendingCompleted;
        public bool DeferCompletedCallback { get; set; }
        public int ApplyNewThemeCallCount { get; private set; }
        public BlockTypeSO LastAppliedTheme { get; private set; }

#pragma warning disable 0067
        public event Action<BlockModel[], Vector3[]> OnBatchSpawned;
        public event Action OnNoMovesLeft;
#pragma warning restore 0067

        public void SpawnBatch(int score) { }
        public void MarkSlotEmpty(int slotIndex) { }
        public bool TryReviveWithPlayableBatch() => true;

        public void ApplyNewThemeToTray(BlockTypeSO newTheme, ThemeTransitionSO transition, Action onCompleted = null)
        {
            ApplyNewThemeCallCount++;
            LastAppliedTheme = newTheme;
            if (DeferCompletedCallback)
            {
                _pendingCompleted = onCompleted;
            }
            else
            {
                onCompleted?.Invoke();
            }
        }

        public void CompleteLastTransition()
        {
            var cb = _pendingCompleted;
            _pendingCompleted = null;
            cb?.Invoke();
        }
    }
}
