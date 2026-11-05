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
            public HapticProfileSO LastProfile { get; private set; }

            public bool TryPlay(HapticProfileSO profile, float runtimeIntensityScale = 1f)
            {
                PlayCount++;
                LastProfile = profile;
                return true;
            }

            public void Reset()
            {
                PlayCount = 0;
                LastProfile = null;
            }
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; } = true;
            public bool IsSupported => true;
            public int PlayCount { get; private set; }

            public bool TryPlay(in CameraShakeRequest request)
            {
                PlayCount++;
                return true;
            }

            public void Reset()
            {
                PlayCount = 0;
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
        private FeedbackCuePlayer _player;
        private FakeGridService _gridService;
        private FakeSpawnService _spawnService;
        private GridView _gridView;

        private FeedbackCueSO _cueBlockPlaced;
        private FeedbackCueSO _cueSingleLine;
        private FeedbackCueSO _cueMultiLine;
        private FeedbackCueSO _cueGameOver;
        private FeedbackCueSO _cueAllClear;

        private HapticProfileSO _hapticBlock;
        private HapticProfileSO _hapticSingle;
        private HapticProfileSO _hapticMulti;
        private HapticProfileSO _hapticGameOver;
        private HapticProfileSO _hapticAllClear;

        [SetUp]
        public void SetUp()
        {
            _fakeHaptics = new FakeHapticService();
            _fakeCamera = new FakeCameraShakeService();
            _player = new FeedbackCuePlayer(
                hapticResolver: () => _fakeHaptics,
                cameraResolver: () => _fakeCamera,
                timeProvider: () => 0f);

            _hapticBlock = ScriptableObject.CreateInstance<HapticProfileSO>();
            _hapticSingle = ScriptableObject.CreateInstance<HapticProfileSO>();
            _hapticMulti = ScriptableObject.CreateInstance<HapticProfileSO>();
            _hapticGameOver = ScriptableObject.CreateInstance<HapticProfileSO>();
            _hapticAllClear = ScriptableObject.CreateInstance<HapticProfileSO>();

            _cueBlockPlaced = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cueBlockPlaced.ConfigureForTest(_hapticBlock, 1f, null, 0f, 0f);

            _cueSingleLine = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cueSingleLine.ConfigureForTest(_hapticSingle, 1f, null, 0f, 0f);

            _cueMultiLine = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cueMultiLine.ConfigureForTest(_hapticMulti, 1f, null, 0f, 0f);

            _cueGameOver = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cueGameOver.ConfigureForTest(_hapticGameOver, 1f, null, 0f, 0f);

            _cueAllClear = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cueAllClear.ConfigureForTest(_hapticAllClear, 1f, null, 0f, 0f);

            _config = ScriptableObject.CreateInstance<PlayGameplayFeedbackConfigSO>();
            _config.ConfigureForTest(
                blockPlacedCue: _cueBlockPlaced,
                singleLineClearCue: _cueSingleLine,
                multiLineClearCue: _cueMultiLine,
                multiLineMinimum: 2,
                gameOverCue: _cueGameOver,
                allClearCue: _cueAllClear);

            _gridService = new FakeGridService();
            _spawnService = new FakeSpawnService();

            _holder = new GameObject("GameplayFeedbackControllerTest");
            _gridView = _holder.AddComponent<GridView>();
            _controller = _holder.AddComponent<PlayGameplayFeedbackController>();

            _controller.InitializeForTest(_config, _player, _gridService, _spawnService, _gridView);
        }

        [TearDown]
        public void TearDown()
        {
            if (_holder != null) UnityEngine.Object.DestroyImmediate(_holder);
            if (_config != null) UnityEngine.Object.DestroyImmediate(_config);
            if (_cueBlockPlaced != null) UnityEngine.Object.DestroyImmediate(_cueBlockPlaced);
            if (_cueSingleLine != null) UnityEngine.Object.DestroyImmediate(_cueSingleLine);
            if (_cueMultiLine != null) UnityEngine.Object.DestroyImmediate(_cueMultiLine);
            if (_cueGameOver != null) UnityEngine.Object.DestroyImmediate(_cueGameOver);
            if (_cueAllClear != null) UnityEngine.Object.DestroyImmediate(_cueAllClear);
            if (_hapticBlock != null) UnityEngine.Object.DestroyImmediate(_hapticBlock);
            if (_hapticSingle != null) UnityEngine.Object.DestroyImmediate(_hapticSingle);
            if (_hapticMulti != null) UnityEngine.Object.DestroyImmediate(_hapticMulti);
            if (_hapticGameOver != null) UnityEngine.Object.DestroyImmediate(_hapticGameOver);
            if (_hapticAllClear != null) UnityEngine.Object.DestroyImmediate(_hapticAllClear);
        }

        [Test]
        public void PlacementResolved_WhenZeroLinesCleared_PlaysBlockPlacedCue()
        {
            var cells = new List<CellPlacementData>
            {
                new CellPlacementData { gridPos = new Vector2Int(2, 3), variantIndex = 0 }
            };

            _gridService.TriggerBlockPlaced(cells);
            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 0, isAllClear: false);

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticBlock, _fakeHaptics.LastProfile);
        }

        [Test]
        public void PlacementResolved_WhenLinesCleared_DoesNotPlayBlockPlacedCue()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 4, linesCleared: 1, isAllClear: false);

            Assert.AreEqual(0, _fakeHaptics.PlayCount);
        }

        [Test]
        public void LineClearPresentation_WhenSingleLine_PlaysSingleLineCue()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 1, isAllClear: false);
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: new Vector3(1f, 0f, 1f));

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticSingle, _fakeHaptics.LastProfile);
        }

        [Test]
        public void LineClearPresentation_WhenMultipleLines_PlaysMultiLineCue()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 3, linesCleared: 3, isAllClear: false);
            _gridView.TriggerLineClearPresentationForTest(lines: 3, origin: new Vector3(2f, 0f, 2f));

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticMulti, _fakeHaptics.LastProfile);
        }

        [Test]
        public void ClearPresentation_WhenAllClear_PlaysAllClearCue_NeverSingleOrMulti()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 2, linesCleared: 2, isAllClear: true);
            _gridView.TriggerLineClearPresentationForTest(lines: 2, origin: new Vector3(1f, 0f, 1f));

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticAllClear, _fakeHaptics.LastProfile);
        }

        [Test]
        public void ClearPresentation_WhenPresentationPrecedesResolution_PlaysAllClearCue()
        {
            // GridView presentation callback arrives first, then placement resolved
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: new Vector3(0f, 0f, 0f));
            Assert.AreEqual(0, _fakeHaptics.PlayCount);

            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 1, isAllClear: true);
            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticAllClear, _fakeHaptics.LastProfile);
        }

        [Test]
        public void ClearPresentation_MultipleQueuedPairs_PreservesFifoOrder()
        {
            // First clear: multi-line non-all-clear
            _gridService.TriggerPlacementResolved(tilesPlaced: 2, linesCleared: 2, isAllClear: false);
            // Second clear: all-clear
            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 1, isAllClear: true);

            Assert.AreEqual(0, _fakeHaptics.PlayCount);

            // First presentation dequeues first pair
            _gridView.TriggerLineClearPresentationForTest(lines: 2, origin: Vector3.zero);
            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticMulti, _fakeHaptics.LastProfile);

            // Second presentation dequeues second pair
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: Vector3.one);
            Assert.AreEqual(2, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticAllClear, _fakeHaptics.LastProfile);
        }

        [Test]
        public void ClearPendingFeedback_OnReinitialize_ClearsQueuesWithoutEmittingCues()
        {
            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 1, isAllClear: true);
            Assert.AreEqual(0, _fakeHaptics.PlayCount);

            // Reinitialize controller before presentation arrives
            _controller.InitializeForTest(_config, _player, _gridService, _spawnService, _gridView);

            // Delayed presentation from previous round should not pair with old resolution
            _gridView.TriggerLineClearPresentationForTest(lines: 1, origin: Vector3.zero);
            Assert.AreEqual(0, _fakeHaptics.PlayCount);
        }

        [Test]
        public void NoMovesLeft_FirstCall_PlaysGameOverCue()
        {
            _spawnService.TriggerNoMovesLeft();

            Assert.AreEqual(1, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticGameOver, _fakeHaptics.LastProfile);
            Assert.IsTrue(_controller.HasPlayedGameOverCue);
        }

        [Test]
        public void NoMovesLeft_RepeatedCall_IsGuardedUntilNextPlacement()
        {
            _spawnService.TriggerNoMovesLeft();
            Assert.AreEqual(1, _fakeHaptics.PlayCount);

            // Second call should be ignored
            _spawnService.TriggerNoMovesLeft();
            Assert.AreEqual(1, _fakeHaptics.PlayCount);

            // New placement resets guard
            _fakeHaptics.Reset();
            _gridService.TriggerPlacementResolved(tilesPlaced: 1, linesCleared: 0, isAllClear: false);
            Assert.AreEqual(1, _fakeHaptics.PlayCount); // Block placed played
            Assert.IsFalse(_controller.HasPlayedGameOverCue);

            // Triggering game over again should now succeed
            _spawnService.TriggerNoMovesLeft();
            Assert.AreEqual(2, _fakeHaptics.PlayCount);
            Assert.AreEqual(_hapticGameOver, _fakeHaptics.LastProfile);
        }
    }
}
