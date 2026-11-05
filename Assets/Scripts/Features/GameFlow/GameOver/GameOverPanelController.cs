using System;
using BlockBlast.Features.Ads;
using BlockBlast.Features.GameFlow.State;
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
            IGameSessionFinalizationService finalizationService = null)
        {
            _panelView = panelView;
            _spawnService = spawnService;
            _flowService = flowService;
            _adService = adService;
            _finalizationService = finalizationService;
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
            if (_spawnService == null)
            {
                ServiceLocator.TryGet(out _spawnService);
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
                    if (_panelView != null)
                    {
                        bool showRevive = _adService != null
                            && _adService.CanOfferRevive
                            && _adService.IsRewardedReviveReady;
                        _panelView.SetReviveAvailable(showRevive);
                        _panelView.Show();
                        _panelView.SetActionsInteractable(!_isActionInFlight);
                    }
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

        public void HandleNoMovesLeft()
        {
            if (_flowService != null)
            {
                _ = _flowService.RequestAsync(GameFlowIntent.ReportGameOver);
            }
            else
            {
                // Fallback direct visual display if flow service is absent
                if (_panelView != null)
                {
                    bool showRevive = _adService != null
                        && _adService.CanOfferRevive
                        && _adService.IsRewardedReviveReady;
                    _panelView.SetReviveAvailable(showRevive);
                    _panelView.Show();
                }
            }
        }

        public void HandleReviveRequested()
        {
            if (_isActionInFlight) return;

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
