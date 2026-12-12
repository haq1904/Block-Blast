using System;
using System.Collections.Generic;
using BlockBlast.Features.ScoreSystem;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldGameplayVisualRouterTest
    {
        private WorldGameplayVisualRouter _router;
        private FakeVisualManager _visualManager;
        private FakeGridService _gridService;
        private FakeScoreService _scoreService;
        private FakeSpawnService _spawnService;

        [SetUp]
        public void SetUp()
        {
            _visualManager = new FakeVisualManager();
            _router = new WorldGameplayVisualRouter(() => _visualManager);
            _gridService = new FakeGridService();
            _scoreService = new FakeScoreService();
            _spawnService = new FakeSpawnService();

            _router.BindGridService(_gridService);
            _router.BindScoreService(_scoreService);
            _router.BindSpawnService(_spawnService);
        }

        [TearDown]
        public void TearDown()
        {
            _router.UnbindAll();
        }

        [Test]
        public void ScoreChanged_ForwardsToVisualManager()
        {
            _scoreService.TriggerScoreChanged(100, 20);

            Assert.AreEqual(1, _visualManager.ScoreChangedCalls);
            Assert.AreEqual(100, _visualManager.LastScoreChangedContext.CurrentScore);
            Assert.AreEqual(20, _visualManager.LastScoreChangedContext.GainedPoints);
        }

        [Test]
        public void ComboChanged_ForwardsToVisualManager()
        {
            _scoreService.TriggerComboChanged(4);

            Assert.AreEqual(1, _visualManager.ComboChangedCalls);
            Assert.AreEqual(4, _visualManager.LastComboContext.CurrentCombo);
        }

        [Test]
        public void LinesCleared_ForwardsToVisualManager()
        {
            _gridService.TriggerLinesCleared(new List<int> { 0 }, new List<int> { 1 });

            Assert.AreEqual(1, _visualManager.LineClearCalls);
            Assert.AreEqual(2, _visualManager.LastLineClearContext.TotalLinesCleared);
        }

        [Test]
        public void PlacementResolved_AllClear_ForwardsToVisualManager()
        {
            _gridService.TriggerPlacementResolved(5, 2, isAllClear: true);

            Assert.AreEqual(1, _visualManager.TableClearCalls);
            Assert.AreEqual(5, _visualManager.LastTableClearContext.TilesCleared);
            Assert.AreEqual(2, _visualManager.LastTableClearContext.TotalLinesCleared);
        }

        [Test]
        public void PlacementResolved_NotAllClear_DoesNotForwardTableClear()
        {
            _gridService.TriggerPlacementResolved(5, 2, isAllClear: false);

            Assert.AreEqual(0, _visualManager.TableClearCalls);
        }

        [Test]
        public void GameOver_GuardsDuplicateTriggers_UntilBatchSpawned()
        {
            _spawnService.TriggerGameOver();
            _spawnService.TriggerGameOver();

            // Must only be called once because of exactly-once guard
            Assert.AreEqual(1, _visualManager.GameOverCalls);

            // New batch resets guard
            _spawnService.TriggerBatchSpawned();
            _spawnService.TriggerGameOver();

            Assert.AreEqual(2, _visualManager.GameOverCalls);
        }

        [Test]
        public void UnbindAll_StopsForwarding()
        {
            _router.UnbindAll();

            _scoreService.TriggerScoreChanged(50, 10);
            _gridService.TriggerLinesCleared(new List<int> { 0 }, null);
            _spawnService.TriggerGameOver();

            Assert.AreEqual(0, _visualManager.ScoreChangedCalls);
            Assert.AreEqual(0, _visualManager.LineClearCalls);
            Assert.AreEqual(0, _visualManager.GameOverCalls);
        }

        [Test]
        public void NullActiveVisualManager_DoesNotThrow()
        {
            var router = new WorldGameplayVisualRouter(() => null);
            router.BindGridService(_gridService);
            router.BindScoreService(_scoreService);
            router.BindSpawnService(_spawnService);

            Assert.DoesNotThrow(() =>
            {
                _scoreService.TriggerScoreChanged(10, 10);
                _gridService.TriggerLinesCleared(new List<int> { 0 }, null);
                _spawnService.TriggerGameOver();
            });

            router.UnbindAll();
        }

        [Test]
        public void OnThemeRotated_ForwardsWorldThemeChangedContext()
        {
            var themeService = new FakeThemeRotationService();
            _router.BindThemeRotationService(themeService);

            themeService.TriggerThemeRotated("wood_crate", "pet_animals", 2, 0.72f);

            Assert.AreEqual(1, _visualManager.ThemeChangedCalls);
            Assert.AreEqual("wood_crate", _visualManager.LastThemeChangedContext.PreviousThemeId);
            Assert.AreEqual("pet_animals", _visualManager.LastThemeChangedContext.NewThemeId);
            Assert.AreEqual(2, _visualManager.LastThemeChangedContext.RotationCount);
            Assert.AreEqual(0.72f, _visualManager.LastThemeChangedContext.TransitionDuration, 0.001f);
        }

        private sealed class FakeThemeRotationService : IThemeRotationService
        {
            public bool IsRotationPending => false;
            public int RotationCount { get; private set; }
            public event System.Action<ThemeRotatedEvent> OnThemeRotated;

            public void CommitPendingAfterPlacement() { }

            public void TriggerThemeRotated(string prevId, string newId, int count, float duration)
            {
                RotationCount = count;
                OnThemeRotated?.Invoke(new ThemeRotatedEvent(prevId, newId, count, duration));
            }
        }

        private sealed class FakeVisualManager : IWorldVisualManager
        {
            public int ScoreChangedCalls { get; private set; }
            public WorldScoreChangedContext LastScoreChangedContext { get; private set; }
            public int ComboChangedCalls { get; private set; }
            public WorldComboContext LastComboContext { get; private set; }
            public int LineClearCalls { get; private set; }
            public WorldLineClearContext LastLineClearContext { get; private set; }
            public int TableClearCalls { get; private set; }
            public WorldTableClearContext LastTableClearContext { get; private set; }
            public int ThemeChangedCalls { get; private set; }
            public WorldThemeChangedContext LastThemeChangedContext { get; private set; }
            public int GameOverCalls { get; private set; }

            public bool IsReadyFor(WorldContentPresentation presentation) => true;
            public bool TrySetPresentation(WorldContentPresentation presentation, out string error) { error = null; return true; }
            public void ApplyScoreSnapshot(in WorldScoreSnapshot snapshot) { }
            public void PlayScoreChanged(in WorldScoreChangedContext context)
            {
                ScoreChangedCalls++;
                LastScoreChangedContext = context;
            }
            public void PlayLineClear(in WorldLineClearContext context)
            {
                LineClearCalls++;
                LastLineClearContext = context;
            }
            public void PlayTableClear(in WorldTableClearContext context)
            {
                TableClearCalls++;
                LastTableClearContext = context;
            }
            public void PlayComboChanged(in WorldComboContext context)
            {
                ComboChangedCalls++;
                LastComboContext = context;
            }
            public void PlayStressStateChanged(in WorldStressContext context) { }
            public void PlayThemeChanged(in WorldThemeChangedContext context)
            {
                ThemeChangedCalls++;
                LastThemeChangedContext = context;
            }
            public void PlayGameOver() => GameOverCalls++;
            public void ResetPresentation() { }
        }

        private sealed class FakeScoreService : IScoreService
        {
            public int CurrentScore { get; set; }
            public int HighScore { get; set; }
            public int RunStartHighScore { get; set; }
            public int CurrentCombo { get; set; }
            public int MaxCombo { get; set; }
            public bool IsPrewarmed { get; set; }
            public int TurnsRemaining { get; set; }

            public event Action<int, int> OnScoreChanged;
            public event Action<int> OnComboChanged;
            public event Action<int> OnHighScoreChanged;

            public void TriggerScoreChanged(int current, int gained) => OnScoreChanged?.Invoke(current, gained);
            public void TriggerComboChanged(int combo) => OnComboChanged?.Invoke(combo);
            public void ResetScore() { }
        }

        private sealed class FakeSpawnService : ISpawnService
        {
            public event Action OnNoMovesLeft;
            public event Action<BlockModel[], Vector3[]> OnBatchSpawned;

            public void TriggerGameOver() => OnNoMovesLeft?.Invoke();
            public void TriggerBatchSpawned() => OnBatchSpawned?.Invoke(Array.Empty<BlockModel>(), Array.Empty<Vector3>());
            public void SpawnBatch(int score) { }
            public void MarkSlotEmpty(int slotIndex) { }
            public bool TryReviveWithPlayableBatch() => true;
        }

        private sealed class FakeGridService : IGridService
        {
            public int GridWidth => 8;
            public int GridHeight => 8;
            public int OccupiedCellCount => 0;
            public float OccupancyRatio => 0.5f;

            public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
            public event Action<List<CellPlacementData>> OnBlockPlaced;
            public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
            public event Action<List<int>, List<int>> OnPreviewLinesToClear;
            public event Action<int, int, bool> OnPlacementResolved;
            public event Action<bool> OnStressStateChanged;

            public void TriggerLinesCleared(List<int> rows, List<int> cols) =>
                OnLinesCleared?.Invoke(rows, cols, new List<Vector3>());

            public void TriggerPlacementResolved(int tiles, int lines, bool isAllClear) =>
                OnPlacementResolved?.Invoke(tiles, lines, isAllClear);

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => Vector3.zero;
            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
            public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
            public bool IsCellOccupied(int col, int row) => false;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }
        }
    }
}
