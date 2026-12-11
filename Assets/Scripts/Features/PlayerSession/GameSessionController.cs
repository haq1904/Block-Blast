using System;
using System.Threading;
using BlockBlast.Core;
using BlockBlast.Features.PlayerData;
using UnityEngine;

namespace BlockBlast.Features.PlayerSession
{
    [DefaultExecutionOrder(-50)]
    public sealed class GameSessionController : MonoBehaviour, IGameSessionFinalizationService
    {
        private IGridService _gridService;
        private ISpawnService _spawnService;
        private IScoreService _scoreService;
        private IGameResultSubmissionService _submissionService;

        private IGameSessionStats _sessionStats;
        private bool _isPendingFinalization;
        private bool _isFinalized;
        private bool _ownsFinalizationRegistration;

        public IGameSessionStats SessionStats => _sessionStats;
        public bool IsFinalized => _isFinalized || (_sessionStats != null && _sessionStats.IsCompleted);
        public bool IsPendingFinalization => _isPendingFinalization;

        public void InitializeForTest(
            IGridService gridService,
            ISpawnService spawnService,
            IScoreService scoreService,
            IGameResultSubmissionService submissionService,
            IGameSessionStats sessionStats = null)
        {
            _gridService = gridService;
            _spawnService = spawnService;
            _scoreService = scoreService;
            _submissionService = submissionService;
            _sessionStats = sessionStats ?? new GameSessionStats();
            _isPendingFinalization = false;
            _isFinalized = false;

            ServiceLocator.Register<IGameSessionFinalizationService>(this);
            _ownsFinalizationRegistration = true;

            SubscribeEvents();
        }

        private void Start()
        {
            if (_sessionStats != null)
            {
                // Already initialized (e.g. in test).
                return;
            }

            if (!ServiceLocator.TryGet<IGridService>(out _gridService) ||
                !ServiceLocator.TryGet<ISpawnService>(out _spawnService) ||
                !ServiceLocator.TryGet<IScoreService>(out _scoreService) ||
                !ServiceLocator.TryGet<IGameResultSubmissionService>(out _submissionService))
            {
                Debug.LogWarning("[GameSessionController] Missing required service dependency. Disabling session controller.", this);
                enabled = false;
                return;
            }

            _sessionStats = new GameSessionStats();
            ServiceLocator.Register<IGameSessionFinalizationService>(this);
            _ownsFinalizationRegistration = true;

            SubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_gridService != null)
            {
                _gridService.OnPlacementResolved += HandlePlacementResolved;
            }

            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft += HandleNoMovesLeft;
            }
        }

        private void UnsubscribeEvents()
        {
            if (_gridService != null)
            {
                _gridService.OnPlacementResolved -= HandlePlacementResolved;
            }

            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
            }
        }

        private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
        {
            if (_sessionStats == null || IsFinalized)
            {
                return;
            }

            _sessionStats.RecordPlacement(tilesPlaced, totalLinesCleared, isAllClear);
        }

        public void HandleNoMovesLeft()
        {
            if (_sessionStats == null || IsFinalized)
            {
                return;
            }

            // Record pending state; do not submit yet so revive decision can proceed
            _isPendingFinalization = true;
        }

        public bool TryFinalizeCurrentRun()
        {
            if (_sessionStats == null || IsFinalized)
            {
                return false;
            }

            _isFinalized = true;
            _isPendingFinalization = false;

            int finalScore = _scoreService != null ? _scoreService.CurrentScore : 0;
            int bestCombo = _scoreService != null ? _scoreService.MaxCombo : 0;
            long completedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            GameResult result = _sessionStats.Complete(finalScore, bestCombo, completedAt);

            if (_submissionService != null)
            {
                _submissionService.Enqueue(result);
                _ = _submissionService.FlushPendingAsync(CancellationToken.None);
            }

            return true;
        }

        public void CancelPendingFinalization()
        {
            _isPendingFinalization = false;
        }

        private void OnDestroy()
        {
            if (_ownsFinalizationRegistration)
            {
                ServiceLocator.Unregister<IGameSessionFinalizationService>(this);
                _ownsFinalizationRegistration = false;
            }

            UnsubscribeEvents();
        }
    }
}
