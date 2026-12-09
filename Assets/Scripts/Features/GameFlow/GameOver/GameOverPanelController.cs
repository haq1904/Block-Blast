using System;
using BlockBlast.Features.Ads;
using BlockBlast.Features.GameFlow.State;
using BlockBlast.Features.PlayerCloud;
using BlockBlast.Features.PlayerSession;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.GameOver
{
    [DisallowMultipleComponent]
    public sealed class GameOverPanelController : MonoBehaviour
    {
        [Tooltip("Passive view managing the game over overlay and action buttons.")]
        [SerializeField] private GameOverPanelView _panelView;

        private ISpawnService _spawnService;
        private IGameFlowStateService _flowService;
        private IAdService _adService;
        private IGameSessionFinalizationService _finalizationService;
        private IScoreService _scoreService;
        private IPlayerCloudService _playerCloudService;

        private bool _isActionInFlight;

        public GameOverPanelView PanelView => _panelView;
        public bool IsActionInFlight => _isActionInFlight;

        private void Awake()
        {
            ResolveDependencies();
        }

        private void Start()
        {
            ResolveDependencies();
            BindEvents();

            if (_flowService != null)
            {
                Synchronize(_flowService.CurrentState);
            }
        }

        private void Update()
        {
            if (_spawnService == null)
            {
                TryLateJoinSpawnService();
            }
        }

        private void TryLateJoinSpawnService()
        {
            if (_spawnService != null || !ServiceLocator.TryGet<ISpawnService>(out var spawnService))
            {
                return;
            }

            _spawnService = spawnService;
            _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
            _spawnService.OnNoMovesLeft += HandleNoMovesLeft;
        }

        public void InitializeForTest(
            GameOverPanelView panelView,
            ISpawnService spawnService,
            IGameFlowStateService flowService,
            IAdService adService = null,
            IGameSessionFinalizationService finalizationService = null,
            IScoreService scoreService = null,
            IPlayerCloudService playerCloudService = null)
        {
            _panelView = panelView;
            _spawnService = spawnService;
            _flowService = flowService;
            _adService = adService;
            _finalizationService = finalizationService;
            _scoreService = scoreService;
            _playerCloudService = playerCloudService;
            BindEvents();

            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
                _flowService.StateChanged += HandleStateChanged;
                Synchronize(_flowService.CurrentState);
            }
        }

        private void OnEnable()
        {
            ResolveDependencies();
            BindEvents();

            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
                _flowService.StateChanged += HandleStateChanged;
                Synchronize(_flowService.CurrentState);
            }
        }

        private void OnDisable()
        {
            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
            }
            UnbindEvents();
        }

        private void OnDestroy()
        {
            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
            }
            UnbindEvents();
        }

        private void ResolveDependencies()
        {
            if (_spawnService == null && ServiceLocator.TryGet(out _spawnService) && isActiveAndEnabled)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
                _spawnService.OnNoMovesLeft += HandleNoMovesLeft;
            }
            if (_flowService == null)
            {
                ServiceLocator.TryGet(out _flowService);
            }
            if (_adService == null)
            {
                ServiceLocator.TryGet(out _adService);
            }
            if (_finalizationService == null)
            {
                ServiceLocator.TryGet(out _finalizationService);
            }
            if (_scoreService == null)
            {
                ServiceLocator.TryGet(out _scoreService);
            }
            if (_playerCloudService == null)
            {
                ServiceLocator.TryGet(out _playerCloudService);
            }
        }

        private void BindEvents()
        {
            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
                _spawnService.OnNoMovesLeft += HandleNoMovesLeft;
            }

            if (_panelView != null)
            {
                _panelView.TryAgainRequested -= HandleTryAgainRequested;
                _panelView.TryAgainRequested += HandleTryAgainRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
                _panelView.HomeRequested += HandleHomeRequested;
                _panelView.ReviveRequested -= HandleReviveRequested;
                _panelView.ReviveRequested += HandleReviveRequested;
            }
        }

        private void UnbindEvents()
        {
            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
            }

            if (_panelView != null)
            {
                _panelView.TryAgainRequested -= HandleTryAgainRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
                _panelView.ReviveRequested -= HandleReviveRequested;
            }
        }

        private void HandleStateChanged(GameFlowStateChange change)
        {
            Synchronize(change.Current);
        }

        public void Synchronize(GameFlowStateId state)
        {
            switch (state)
            {
                case GameFlowStateId.GameOver:
                    PresentGameOverPanel();
                    break;

                case GameFlowStateId.Playing:
                    if (_panelView != null && _panelView.IsVisible)
                    {
                        _panelView.Hide();
                    }
                    break;

                case GameFlowStateId.RestartingPlay:
                case GameFlowStateId.ReturningToLobby:
                    if (_panelView != null)
                    {
                        _panelView.SetActionsInteractable(false);
                    }
                    break;

                default:
                    if (_panelView != null && _panelView.IsVisible)
                    {
                        _panelView.Hide();
                    }
                    break;
            }
        }

        private void PresentGameOverPanel()
        {
            if (_panelView == null)
            {
                return;
            }

            ResolveDependencies();
            ApplyScoreSummary();

            bool showRevive = _adService != null
                && _adService.CanOfferRevive
                && _adService.IsRewardedReviveReady;
            _panelView.SetReviveAvailable(showRevive);
            _panelView.Show();
            _panelView.SetActionsInteractable(!_isActionInFlight);
        }

        private void ApplyScoreSummary()
        {
            if (_panelView == null)
            {
                return;
            }

            int currentScore = _scoreService != null ? Mathf.Max(0, _scoreService.CurrentScore) : 0;
            int cloudBest = _playerCloudService?.CachedSnapshot?.LifetimeStats != null
                ? Mathf.Max(0, _playerCloudService.CachedSnapshot.LifetimeStats.BestScore)
                : 0;
            int runStartBest = _scoreService != null ? Mathf.Max(0, _scoreService.RunStartHighScore) : 0;
            int serviceBest = _scoreService != null ? Mathf.Max(0, _scoreService.HighScore) : 0;

            int baselineBest = Mathf.Max(runStartBest, cloudBest);
            int bestScore = Mathf.Max(currentScore, Mathf.Max(serviceBest, cloudBest));
            bool isNewBest = _scoreService != null && currentScore > 0 && currentScore > baselineBest;

            _panelView.SetScoreSummary(currentScore, bestScore, isNewBest);
        }

        public void HandleNoMovesLeft()
        {
            ResolveDependencies();

            if (_flowService != null)
            {
                _ = _flowService.RequestAsync(GameFlowIntent.ReportGameOver);
            }
            else
            {
                PresentGameOverPanel();
            }
        }

        public void HandleReviveRequested()
        {
            if (_isActionInFlight) return;

            ResolveDependencies();
            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

            if (_adService == null)
            {
                _isActionInFlight = false;
                _panelView?.SetReviveAvailable(false);
                RestoreInteractableIfAlive();
                return;
            }

            _adService.TryShowRewardedRevive(
                onRewardGranted: () =>
                {
                    _isActionInFlight = false;
                    bool revived = _spawnService != null && _spawnService.TryReviveWithPlayableBatch();
                    if (revived)
                    {
                        _finalizationService?.CancelPendingFinalization();
                        if (_flowService != null)
                        {
                            _ = _flowService.RequestAsync(GameFlowIntent.ReviveSucceeded);
                        }
                        else
                        {
                            _panelView?.Hide();
                        }
                    }
                    else
                    {
                        _panelView?.SetReviveAvailable(false);
                        RestoreInteractableIfAlive();
                    }
                },
                onUnavailableOrFailed: () =>
                {
                    _isActionInFlight = false;
                    _panelView?.SetReviveAvailable(false);
                    RestoreInteractableIfAlive();
                });
        }

        public void HandleTryAgainRequested()
        {
            if (_isActionInFlight) return;

            ResolveDependencies();
            if (_flowService != null && _flowService.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

            bool wasFirstFinalization = _finalizationService != null && _finalizationService.TryFinalizeCurrentRun();
            if (wasFirstFinalization && _adService != null)
            {
                _adService.RecordFinalizedRun();
            }

            Action proceedToReload = async () =>
            {
                try
                {
                    if (_flowService != null)
                    {
                        var result = await _flowService.RequestAsync(GameFlowIntent.RestartPlay);
                        if (!result.IsSuccess)
                        {
                            RestoreInteractableIfAlive();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GameOverPanelController] Failed to restart Play scene: {ex.Message}");
                    RestoreInteractableIfAlive();
                }
                finally
                {
                    _isActionInFlight = false;
                }
            };

            if (_adService != null)
            {
                _adService.TryShowEligibleGameOverInterstitial(proceedToReload);
            }
            else
            {
                proceedToReload();
            }
        }

        public void HandleHomeRequested()
        {
            if (_isActionInFlight) return;

            ResolveDependencies();
            if (_flowService != null && _flowService.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

            bool wasFirstFinalization = _finalizationService != null && _finalizationService.TryFinalizeCurrentRun();
            if (wasFirstFinalization && _adService != null)
            {
                _adService.RecordFinalizedRun();
            }

            Action proceedToHome = async () =>
            {
                try
                {
                    if (_flowService != null)
                    {
                        var result = await _flowService.RequestAsync(GameFlowIntent.ReturnHome);
                        if (!result.IsSuccess)
                        {
                            RestoreInteractableIfAlive();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GameOverPanelController] Failed to navigate to Lobby: {ex.Message}");
                    RestoreInteractableIfAlive();
                }
                finally
                {
                    _isActionInFlight = false;
                }
            };

            if (_adService != null)
            {
                _adService.TryShowEligibleGameOverInterstitial(proceedToHome);
            }
            else
            {
                proceedToHome();
            }
        }

        private void RestoreInteractableIfAlive()
        {
            if (this != null && gameObject != null && _panelView != null)
            {
                _panelView.SetActionsInteractable(true);
            }
        }
    }
}
