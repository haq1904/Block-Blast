using System;
using System.Threading;
using BlockBlast.Features.Ads;
using BlockBlast.Features.GameFlow.Navigation;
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
        private IGameSceneNavigator _navigator;
        private IAdService _adService;
        private IGameSessionFinalizationService _finalizationService;

        private bool _isActionInFlight;
        private readonly CancellationTokenSource _destroyCts = new CancellationTokenSource();

        public GameOverPanelView PanelView => _panelView;
        public bool IsActionInFlight => _isActionInFlight;

        private void Start()
        {
            ResolveDependencies();
            BindEvents();
        }

        public void InitializeForTest(
            GameOverPanelView panelView,
            ISpawnService spawnService,
            IGameSceneNavigator navigator,
            IAdService adService = null,
            IGameSessionFinalizationService finalizationService = null)
        {
            _panelView = panelView;
            _spawnService = spawnService;
            _navigator = navigator;
            _adService = adService;
            _finalizationService = finalizationService;
            BindEvents();
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void OnDestroy()
        {
            _destroyCts.Cancel();
            _destroyCts.Dispose();
            UnbindEvents();
        }

        private void ResolveDependencies()
        {
            if (_spawnService == null)
            {
                ServiceLocator.TryGet(out _spawnService);
            }
            if (_navigator == null)
            {
                ServiceLocator.TryGet(out _navigator);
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

        public void HandleNoMovesLeft()
        {
            if (_panelView != null)
            {
                bool canOfferRevive = _adService != null && _adService.CanOfferRevive;
                _panelView.SetReviveAvailable(canOfferRevive);
                _panelView.Show();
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
                        _panelView?.Hide();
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
            if (_navigator != null && _navigator.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

            _finalizationService?.FinalizeCurrentRun();

            Action proceedToReload = async () =>
            {
                try
                {
                    if (_navigator != null)
                    {
                        await _navigator.ReloadPlayAsync(
                            SceneTransitionPresentation.LoadingScreen,
                            cancellationToken: _destroyCts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    RestoreInteractableIfAlive();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GameOverPanelController] Failed to reload Play scene: {ex.Message}");
                    RestoreInteractableIfAlive();
                }
                finally
                {
                    _isActionInFlight = false;
                }
            };

            if (_adService != null)
            {
                _adService.TryShowGameOverInterstitial(proceedToReload);
            }
            else
            {
                proceedToReload();
            }
        }

        public void HandleHomeRequested()
        {
            if (_isActionInFlight) return;
            if (_navigator != null && _navigator.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

            _finalizationService?.FinalizeCurrentRun();

            Action proceedToHome = async () =>
            {
                try
                {
                    if (_navigator != null)
                    {
                        await _navigator.LoadAsync(
                            GameSceneRoute.Lobby,
                            SceneTransitionPresentation.LoadingScreen,
                            cancellationToken: _destroyCts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    RestoreInteractableIfAlive();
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
                _adService.TryShowGameOverInterstitial(proceedToHome);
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
