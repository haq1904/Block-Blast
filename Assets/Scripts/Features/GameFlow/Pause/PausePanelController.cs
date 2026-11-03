using System;
using System.Threading;
using BlockBlast.Features.GameFlow.Navigation;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Pause
{
    [DisallowMultipleComponent]
    public sealed class PausePanelController : MonoBehaviour
    {
        [Tooltip("Passive view managing the pause overlay and its buttons.")]
        [SerializeField] private PausePanelView _panelView;

        [Tooltip("Header pause button in HUD layout.")]
        [SerializeField] private Button _pauseHudButton;

        private IGameSceneNavigator _navigator;
        private bool _isActionInFlight;
        private readonly CancellationTokenSource _destroyCts = new CancellationTokenSource();

        public PausePanelView PanelView => _panelView;
        public Button PauseHudButton => _pauseHudButton;
        public bool IsActionInFlight => _isActionInFlight;

        private void Start()
        {
            if (_navigator == null)
            {
                ServiceLocator.TryGet<IGameSceneNavigator>(out _navigator);
            }

            BindEvents();
        }

        public void InitializeForTest(
            PausePanelView panelView,
            Button pauseHudButton,
            IGameSceneNavigator navigator)
        {
            _panelView = panelView;
            _pauseHudButton = pauseHudButton;
            _navigator = navigator;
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

        private void BindEvents()
        {
            if (_pauseHudButton != null)
            {
                _pauseHudButton.onClick.RemoveListener(HandlePauseHudClicked);
                _pauseHudButton.onClick.AddListener(HandlePauseHudClicked);
            }

            if (_panelView != null)
            {
                _panelView.ContinueRequested -= HandleContinueRequested;
                _panelView.ContinueRequested += HandleContinueRequested;
                _panelView.RestartRequested -= HandleRestartRequested;
                _panelView.RestartRequested += HandleRestartRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
                _panelView.HomeRequested += HandleHomeRequested;
            }
        }

        private void UnbindEvents()
        {
            if (_pauseHudButton != null)
            {
                _pauseHudButton.onClick.RemoveListener(HandlePauseHudClicked);
            }

            if (_panelView != null)
            {
                _panelView.ContinueRequested -= HandleContinueRequested;
                _panelView.RestartRequested -= HandleRestartRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
            }
        }

        public void HandlePauseHudClicked()
        {
            if (_panelView != null)
            {
                _panelView.Show();
            }
        }

        public void HandleContinueRequested()
        {
            if (_panelView != null)
            {
                _panelView.Hide();
            }
        }

        public async void HandleRestartRequested()
        {
            if (_isActionInFlight) return;
            if (_navigator != null && _navigator.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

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
                Debug.LogError($"[PausePanelController] Failed to restart Play scene: {ex.Message}");
                RestoreInteractableIfAlive();
            }
            finally
            {
                _isActionInFlight = false;
            }
        }

        public async void HandleHomeRequested()
        {
            if (_isActionInFlight) return;
            if (_navigator != null && _navigator.IsTransitioning) return;

            _isActionInFlight = true;
            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }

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
                Debug.LogError($"[PausePanelController] Failed to navigate to Lobby: {ex.Message}");
                RestoreInteractableIfAlive();
            }
            finally
            {
                _isActionInFlight = false;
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
