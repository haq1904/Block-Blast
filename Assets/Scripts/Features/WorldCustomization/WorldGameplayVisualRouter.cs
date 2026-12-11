using System;
using System.Collections.Generic;
using BlockBlast.Features.ScoreSystem;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Pure C# coordinator that subscribes to gameplay events (Grid, Score, Spawn)
    /// and dispatches typed world reaction contexts to the active world's IWorldVisualManager.
    /// </summary>
    public sealed class WorldGameplayVisualRouter
    {
        private readonly Func<IWorldVisualManager> _activeVisualManagerProvider;

        private IGridService _boundGrid;
        private IScoreService _boundScore;
        private ISpawnService _boundSpawn;
        private IThemeRotationService _boundThemeRotation;

        private bool _hasTriggeredGameOverForCurrentRun;

        public IGridService BoundGrid => _boundGrid;
        public IScoreService BoundScore => _boundScore;
        public ISpawnService BoundSpawn => _boundSpawn;
        public IThemeRotationService BoundThemeRotation => _boundThemeRotation;

        public WorldGameplayVisualRouter(Func<IWorldVisualManager> activeVisualManagerProvider)
        {
            _activeVisualManagerProvider = activeVisualManagerProvider ?? throw new ArgumentNullException(nameof(activeVisualManagerProvider));
        }

        private IWorldVisualManager ActiveVisualManager => _activeVisualManagerProvider();

        public void BindGridService(IGridService grid)
        {
            if (ReferenceEquals(_boundGrid, grid)) return;
            UnbindGridService();

            _boundGrid = grid;
            if (_boundGrid != null)
            {
                _boundGrid.OnLinesCleared += HandleLinesCleared;
                _boundGrid.OnPlacementResolved += HandlePlacementResolved;
                _boundGrid.OnStressStateChanged += HandleStressStateChanged;
            }
        }

        public void BindScoreService(IScoreService score)
        {
            if (ReferenceEquals(_boundScore, score)) return;
            UnbindScoreService();

            _boundScore = score;
            if (_boundScore != null)
            {
                _boundScore.OnScoreChanged += HandleScoreChanged;
                _boundScore.OnComboChanged += HandleComboChanged;
                SynchronizeScoreSnapshot();
            }
        }

        public void BindSpawnService(ISpawnService spawn)
        {
            if (ReferenceEquals(_boundSpawn, spawn)) return;
            UnbindSpawnService();

            _boundSpawn = spawn;
            if (_boundSpawn != null)
            {
                _hasTriggeredGameOverForCurrentRun = false;
                _boundSpawn.OnNoMovesLeft += HandleGameOver;
                _boundSpawn.OnBatchSpawned += HandleBatchSpawned;
            }
        }

        public void BindThemeRotationService(IThemeRotationService themeRotation)
        {
            if (ReferenceEquals(_boundThemeRotation, themeRotation)) return;
            UnbindThemeRotationService();

            _boundThemeRotation = themeRotation;
            if (_boundThemeRotation != null)
            {
                _boundThemeRotation.OnThemeRotated += HandleThemeRotated;
            }
        }

        public void UnbindAll()
        {
            UnbindGridService();
            UnbindScoreService();
            UnbindSpawnService();
            UnbindThemeRotationService();
        }

        public void UnbindGridService()
        {
            if (_boundGrid != null)
            {
                _boundGrid.OnLinesCleared -= HandleLinesCleared;
                _boundGrid.OnPlacementResolved -= HandlePlacementResolved;
                _boundGrid.OnStressStateChanged -= HandleStressStateChanged;
                _boundGrid = null;
            }
        }

        public void UnbindScoreService()
        {
            if (_boundScore != null)
            {
                _boundScore.OnScoreChanged -= HandleScoreChanged;
                _boundScore.OnComboChanged -= HandleComboChanged;
                _boundScore = null;
            }
        }

        public void UnbindSpawnService()
        {
            if (_boundSpawn != null)
            {
                _boundSpawn.OnNoMovesLeft -= HandleGameOver;
                _boundSpawn.OnBatchSpawned -= HandleBatchSpawned;
                _boundSpawn = null;
            }
        }

        public void UnbindThemeRotationService()
        {
            if (_boundThemeRotation != null)
            {
                _boundThemeRotation.OnThemeRotated -= HandleThemeRotated;
                _boundThemeRotation = null;
            }
        }

        public void SynchronizeScoreSnapshot()
        {
            if (_boundScore != null)
            {
                var snapshot = new WorldScoreSnapshot(_boundScore.CurrentScore, _boundScore.RunStartHighScore);
                ActiveVisualManager?.ApplyScoreSnapshot(snapshot);
            }
        }

        private void HandleScoreChanged(int currentScore, int gainedPoints)
        {
            var context = new WorldScoreChangedContext(currentScore, gainedPoints);
            ActiveVisualManager?.PlayScoreChanged(context);
        }

        private void HandleComboChanged(int combo)
        {
            var context = new WorldComboContext(combo);
            ActiveVisualManager?.PlayComboChanged(context);
        }

        private void HandleLinesCleared(List<int> rows, List<int> cols, List<Vector3> comboPositions)
        {
            int total = (rows != null ? rows.Count : 0) + (cols != null ? cols.Count : 0);
            var context = new WorldLineClearContext(total, rows, cols, comboPositions);
            ActiveVisualManager?.PlayLineClear(context);
        }

        private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
        {
            if (isAllClear)
            {
                var context = new WorldTableClearContext(tilesPlaced, totalLinesCleared);
                ActiveVisualManager?.PlayTableClear(context);
            }
        }

        private void HandleStressStateChanged(bool inStress)
        {
            float ratio = _boundGrid?.OccupancyRatio ?? 0f;
            var context = new WorldStressContext(inStress, ratio);
            ActiveVisualManager?.PlayStressStateChanged(context);
        }

        private void HandleBatchSpawned(BlockModel[] blocks, Vector3[] positions)
        {
            _hasTriggeredGameOverForCurrentRun = false;
        }

        private void HandleGameOver()
        {
            if (_hasTriggeredGameOverForCurrentRun) return;
            _hasTriggeredGameOverForCurrentRun = true;
            ActiveVisualManager?.PlayGameOver();
        }

        private void HandleThemeRotated(ThemeRotatedEvent evt)
        {
            var context = new WorldThemeChangedContext(
                evt.PreviousThemeId,
                evt.NewThemeId,
                evt.RotationCount,
                evt.TransitionDuration);
            ActiveVisualManager?.PlayThemeChanged(context);
        }
    }
}
