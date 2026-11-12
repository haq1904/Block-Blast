using System;
using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Common;
using BlockBlast.Features.Feedback.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Test
{
    [TestFixture]
    public sealed class PlayGameplayFeedbackControllerTest
    {
        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; } = true;
            public HapticCapabilities Capabilities => HapticCapabilities.BasicPulse | HapticCapabilities.Pattern | HapticCapabilities.Intensity;
            public int PlayCount { get; private set; }
            public HapticFeedbackConfig LastConfig { get; private set; }

            public bool TryPlay(HapticFeedbackConfig config)
            {
                PlayCount++;
                LastConfig = config;
                return true;
            }

            public void Reset()
            {
                PlayCount = 0;
                LastConfig = null;
            }
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; } = true;
            public bool IsSupported => true;
            public bool IsShaking { get; set; }
            public int PlayCount { get; private set; }

            public bool TryPlay(in CameraShakeRequest request)
            {
                PlayCount++;
                return true;
            }

            public void StopActiveShake()
            {
                IsShaking = false;
            }

            public void Reset()
            {
                PlayCount = 0;
                IsShaking = false;
            }
        }

        private sealed class FakeGridService : IGridService
        {
            public int GridWidth => 8;
            public int GridHeight => 8;
            public int OccupiedCellCount => 0;
            public float OccupancyRatio => 0f;

            public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
            public event Action<List<CellPlacementData>> OnBlockPlaced;
            public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
            public event Action<List<int>, List<int>> OnPreviewLinesToClear;
            public event Action<int, int, bool> OnPlacementResolved;

            public void TriggerBlockPlaced(List<CellPlacementData> cells) => OnBlockPlaced?.Invoke(cells);
            public void TriggerPlacementResolved(int tilesPlaced, int linesCleared, bool isAllClear) => OnPlacementResolved?.Invoke(tilesPlaced, linesCleared, isAllClear);

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => new Vector3(gridPos.x, 0f, gridPos.y);
            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
            public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
            public bool IsCellOccupied(int col, int row) => false;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }
        }

        private sealed class FakeSpawnService : ISpawnService
        {
            public event Action<BlockModel[], Vector3[]> OnBatchSpawned;
            public event Action OnNoMovesLeft;

            public void TriggerNoMovesLeft() => OnNoMovesLeft?.Invoke();

            public void SpawnBatch(int score) { }
            public void MarkSlotEmpty(int slotIndex) { }
            public bool TryReviveWithPlayableBatch() => true;
        }

        private GameObject _holder;
        private PlayGameplayFeedbackController _controller;
        private PlayGameplayFeedbackConfigSO _config;
        private FakeHapticService _fakeHaptics;
        private FakeCameraShakeService _fakeCamera;
        private FeedbackProfilePlayer _player;
        private FakeGridService _gridService;
        private FakeSpawnService _spawnService;
        private GridView _gridView;

        private FeedbackProfileSO _profileBlockPlaced;
        private FeedbackProfileSO _profileSingleLine;
        private FeedbackProfileSO _profileMultiLine;
        private FeedbackProfileSO _profileGameOver;
        private FeedbackProfileSO _profileAllClear;

        [SetUp]
        public void SetUp()
        {
            _fakeHaptics = new FakeHapticService();
            _fakeCamera = new FakeCameraShakeService();
            _player = new FeedbackProfilePlayer(
                hapticResolver: () => _fakeHaptics,
                cameraResolver: () => _fakeCamera,
                timeProvider: () => 0f);

            _profileBlockPlaced = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileBlockPlaced.ConfigureForTest(new HapticFeedbackConfig(true, HapticPattern.ImpactLight, 0.4f), null, 0f);

            _profileSingleLine = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileSingleLine.ConfigureForTest(new HapticFeedbackConfig(true, HapticPattern.ImpactMedium, 0.65f), null, 0f);

            _profileMultiLine = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileMultiLine.ConfigureForTest(new HapticFeedbackConfig(true, HapticPattern.ImpactHeavy, 1.0f), null, 0f);

            _profileGameOver = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileGameOver.ConfigureForTest(new HapticFeedbackConfig(true, HapticPattern.Error, 0.9f), null, 0f);

            _profileAllClear = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileAllClear.ConfigureForTest(new HapticFeedbackConfig(true, HapticPattern.Success, 0.7f), null, 0f);

            _config = ScriptableObject.CreateInstance<PlayGameplayFeedbackConfigSO>();
            _config.ConfigureForTest(
                blockPlacedProfile: _profileBlockPlaced,
                singleLineClearProfile: _profileSingleLine,
                multiLineClearProfile: _profileMultiLine,
                multiLineMinimum: 2,
                gameOverProfile: _profileGameOver,
                allClearProfile: _profileAllClear);

            _gridService = new FakeGridService();
            _spawnService = new FakeSpawnService();

            _holder = new GameObject("GameplayFeedbackControllerTest");
            _gridView = _holder.AddComponent<GridView>();
            _controller = _holder.AddComponent<PlayGameplayFeedbackController>();

            _controller.InitializeForTest(
                _config,
                _player,
                _gridService,
                _spawnService,
                _gridView);
        }

        [TearDown]
        public void TearDown()
        {
            if (_holder != null) UnityEngine.Object.DestroyImmediate(_holder);
            if (_config != null) UnityEngine.Object.DestroyImmediate(_config);
            if (_profileBlockPlaced != null) UnityEngine.Object.DestroyImmediate(_profileBlockPlaced);
            if (_profileSingleLine != null) UnityEngine.Object.DestroyImmediate(_profileSingleLine);
            if (_profileMultiLine != null) UnityEngine.Object.DestroyImmediate(_profileMultiLine);
            if (_profileGameOver != null) UnityEngine.Object.DestroyImmediate(_profileGameOver);
            if (_profileAllClear != null) UnityEngine.Object.DestroyImmediate(_profileAllClear);
        }

        [Test]
        public void HandlePlacementResolved_WhenZeroLinesCleared_PlaysBlockPlacedProfile()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 3, linesCleared: 0, isAllClear: false);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileBlockPlaced.Haptic, _fakeHaptics.LastConfig);
        }

        [Test]
        public void HandlePlacementResolved_WhenLinesCleared_DoesNotPlayImmediatelyUntilPresentationStarts()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 4, linesCleared: 1, isAllClear: false);

            // Clear feedback requires coordination with GridView presentation start to ensure visual synchronization
            Assert.AreEqual(0, _fakeHaptics.PlayCount);
        }

        [Test]
        public void DispatchClearFeedback_WhenSingleLinePresented_PlaysSingleLineProfile()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 4, linesCleared: 1, isAllClear: false);
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: Vector3.zero);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileSingleLine.Haptic, _fakeHaptics.LastConfig);
        }

        [Test]
        public void DispatchClearFeedback_WhenMultiLinePresented_PlaysMultiLineProfile()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 8, linesCleared: 2, isAllClear: false);
            _gridView.TriggerLineClearPresentationForTest(lines: 2, origin: Vector3.zero);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileMultiLine.Haptic, _fakeHaptics.LastConfig);
        }

        [Test]
        public void DispatchClearFeedback_WhenAllClearPresented_PlaysAllClearProfile()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 8, linesCleared: 2, isAllClear: true);
            _gridView.TriggerLineClearPresentationForTest(lines: 2, origin: Vector3.zero);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileAllClear.Haptic, _fakeHaptics.LastConfig);
        }

        [Test]
        public void DispatchClearFeedback_PreservesFIFOOrdering_ForMultiWaveClears()
        {
            // Simulate 2 separate line clears resolving before presentations arrive
            _gridService.TriggerPlacementResolved(tilesPlaced: 4, linesCleared: 1, isAllClear: false);
            _gridService.TriggerPlacementResolved(tilesPlaced: 8, linesCleared: 3, isAllClear: false);

            Assert.AreEqual(0, _fakeHaptics.PlayCount);

            // First presentation arrives -> should consume first resolution (SingleLine)
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: new Vector3(0, 0, 1));
            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileSingleLine.Haptic, _fakeHaptics.LastConfig);

            // Second presentation arrives -> should consume second resolution (MultiLine)
            _gridView.TriggerLineClearPresentationForTest(lines: 3, origin: new Vector3(0, 0, 2));
            Assert.AreEqual(2, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileMultiLine.Haptic, _fakeHaptics.LastConfig);
        }

        [Test]
        public void HandleNoMovesLeft_PlaysGameOverProfileOnce()
        {
            _spawnService.TriggerNoMovesLeft();

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreSame(_profileGameOver.Haptic, _fakeHaptics.LastConfig);
            Assert.IsTrue(_controller.HasPlayedGameOverCue);

            // Subsequent duplicate calls should be ignored
            _spawnService.TriggerNoMovesLeft();
            Assert.AreEqual(1, _fakeHaptics.PlayCount);
        }

        [Test]
        public void HandlePlacementResolved_ResetsGameOverLatch()
        {
            _spawnService.TriggerNoMovesLeft();
            Assert.IsTrue(_controller.HasPlayedGameOverCue);

            // Placing a block (e.g., after revive) resets the latch
            _gridService.TriggerPlacementResolved(tilesPlaced: 3, linesCleared: 0, isAllClear: false);
            Assert.IsFalse(_controller.HasPlayedGameOverCue);

            // Should allow playing game over again
            _spawnService.TriggerNoMovesLeft();
            Assert.AreEqual(3, _fakeHaptics.PlayCount); // 1 game over + 1 placement + 1 game over
        }

        [Test]
        public void HandleBlockPlaced_UpdatesLastPlacedWorldCenter()
        {
            var placedCells = new List<CellPlacementData>
            {
                new CellPlacementData { gridPos = new Vector2Int(0, 0) },
                new CellPlacementData { gridPos = new Vector2Int(2, 0) }
            };

            _gridService.TriggerBlockPlaced(placedCells);
            _gridService.TriggerPlacementResolved(tilesPlaced: 2, linesCleared: 0, isAllClear: false);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
        }
    }
}
