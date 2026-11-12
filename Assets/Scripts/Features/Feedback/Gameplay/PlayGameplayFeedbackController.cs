using System.Collections.Generic;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Gameplay
{
    /// <summary>
    /// Coordinates tactile and screen shake feedback during gameplay sessions
    /// in response to block placement, line clears, and game-over events.
    /// </summary>
    public class PlayGameplayFeedbackController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PlayGameplayFeedbackConfigSO _config;

        [Header("Scene References")]
        [SerializeField] private GridView _gridView;

        private readonly struct ClearPresentation
        {
            public readonly int TotalLines;
            public readonly Vector3 Origin;

            public ClearPresentation(int totalLines, Vector3 origin)
            {
                TotalLines = totalLines;
                Origin = origin;
            }
        }

        private readonly struct ClearResolution
        {
            public readonly int TotalLinesCleared;
            public readonly bool IsAllClear;

            public ClearResolution(int totalLinesCleared, bool isAllClear)
            {
                TotalLinesCleared = totalLinesCleared;
                IsAllClear = isAllClear;
            }
        }

        private readonly Queue<ClearPresentation> _pendingClearPresentations = new Queue<ClearPresentation>();
        private readonly Queue<ClearResolution> _pendingClearResolutions = new Queue<ClearResolution>();

        private IGridService _gridService;
        private ISpawnService _spawnService;
        private FeedbackProfilePlayer _feedbackPlayer;
        private Vector3 _lastPlacedWorldCenter = Vector3.zero;
        private bool _hasPlayedGameOverCue;
        private bool _isInitialized;

        public PlayGameplayFeedbackConfigSO Config => _config;
        public GridView GridView => _gridView;
        public bool HasPlayedGameOverCue => _hasPlayedGameOverCue;

        private void Awake()
        {
            if (_feedbackPlayer == null)
            {
                _feedbackPlayer = new FeedbackProfilePlayer();
            }
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                ServiceLocator.TryGet(out _gridService);
                ServiceLocator.TryGet(out _spawnService);

                if (_gridView == null)
                {
                    _gridView = FindAnyObjectByType<GridView>();
                }

                SubscribeEvents();
                _isInitialized = true;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ClearPendingClearFeedback();
        }

        public void InitializeForTest(
            PlayGameplayFeedbackConfigSO config,
            FeedbackProfilePlayer feedbackPlayer,
            IGridService gridService,
            ISpawnService spawnService,
            GridView gridView = null)
        {
            UnsubscribeEvents();
            ClearPendingClearFeedback();

            _config = config;
            _feedbackPlayer = feedbackPlayer;
            _gridService = gridService;
            _spawnService = spawnService;
            _gridView = gridView;

            SubscribeEvents();
            _isInitialized = true;
        }

        private void SubscribeEvents()
        {
            if (_gridService != null)
            {
                _gridService.OnBlockPlaced += HandleBlockPlaced;
                _gridService.OnPlacementResolved += HandlePlacementResolved;
            }

            if (_gridView != null)
            {
                _gridView.OnLineClearPresentationStarted += HandleLineClearPresentation;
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
                _gridService.OnBlockPlaced -= HandleBlockPlaced;
                _gridService.OnPlacementResolved -= HandlePlacementResolved;
            }

            if (_gridView != null)
            {
                _gridView.OnLineClearPresentationStarted -= HandleLineClearPresentation;
            }

            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
            }
        }

        private void HandleBlockPlaced(List<CellPlacementData> placedCells)
        {
            if (placedCells != null && placedCells.Count > 0 && _gridService != null)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < placedCells.Count; i++)
                {
                    sum += _gridService.GetWorldPositionFromGrid(placedCells[i].gridPos);
                }
                _lastPlacedWorldCenter = sum / placedCells.Count;
            }
        }

        private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
        {
            _hasPlayedGameOverCue = false;

            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            // Only trigger placement feedback if no lines were cleared (clears provide their own stronger feedback)
            if (totalLinesCleared == 0)
            {
                _feedbackPlayer.TryPlay(_config.BlockPlacedProfile, _lastPlacedWorldCenter);
                return;
            }

            _pendingClearResolutions.Enqueue(new ClearResolution(totalLinesCleared, isAllClear));
            DispatchReadyClearFeedback();
        }

        private void HandleLineClearPresentation(int totalLines, Vector3 origin)
        {
            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            _pendingClearPresentations.Enqueue(new ClearPresentation(totalLines, origin));
            DispatchReadyClearFeedback();
        }

        private void DispatchReadyClearFeedback()
        {
            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            while (_pendingClearPresentations.Count > 0 && _pendingClearResolutions.Count > 0)
            {
                ClearPresentation presentation = _pendingClearPresentations.Dequeue();
                ClearResolution resolution = _pendingClearResolutions.Dequeue();

                FeedbackProfileSO targetProfile = resolution.IsAllClear
                    ? _config.AllClearProfile
                    : resolution.TotalLinesCleared >= _config.MultiLineMinimum
                        ? _config.MultiLineClearProfile
                        : _config.SingleLineClearProfile;

                _feedbackPlayer.TryPlay(targetProfile, presentation.Origin);
            }
        }

        private void ClearPendingClearFeedback()
        {
            _pendingClearPresentations.Clear();
            _pendingClearResolutions.Clear();
        }

        private void HandleNoMovesLeft()
        {
            if (_hasPlayedGameOverCue || _config == null || _feedbackPlayer == null)
            {
                return;
            }

            _hasPlayedGameOverCue = true;
            Vector3 cuePosition = _lastPlacedWorldCenter != Vector3.zero ? _lastPlacedWorldCenter : transform.position;
            _feedbackPlayer.TryPlay(_config.GameOverProfile, cuePosition);
        }
    }
}
