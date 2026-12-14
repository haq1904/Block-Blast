using System;
using System.Threading.Tasks;
using BlockBlast.Features.BlockSystem;
using BlockBlast.Features.GameFlow.State;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Pause
{
    [DisallowMultipleComponent]
    public sealed class PausePanelController : MonoBehaviour, IPlayWorldPauseVisualSignalSource
    {
        [Tooltip("Passive view managing the pause overlay and its buttons.")]
        [SerializeField] private PausePanelView _panelView;

        [Tooltip("World button view forwarding clicks from the 3D pause hitbox.")]
        [SerializeField] private PlayWorldPauseButtonView _worldPauseButton;

        private IGameFlowStateService _flowService;
        private IDragSettingsService _dragSettingsService;
        private bool _isActionInFlight;
        private IPlayWorldPauseVisualSignalReceiver _activeVisualReceiver;

        public PausePanelView PanelView => _panelView;
        public PlayWorldPauseButtonView WorldPauseButton => _worldPauseButton;
        public bool IsActionInFlight => _isActionInFlight;
        public IPlayWorldPauseVisualSignalReceiver ActiveVisualReceiver => _activeVisualReceiver;

        private void Awake()
        {
            ServiceLocator.TryGet<IGameFlowStateService>(out _flowService);
            ServiceLocator.TryGet<IDragSettingsService>(out _dragSettingsService);
        }

        private void Start()
        {
            if (_flowService == null)
            {
                ServiceLocator.TryGet<IGameFlowStateService>(out _flowService);
            }

            BindEvents();

            if (_flowService != null)
            {
                Synchronize(_flowService.CurrentState);
            }
        }

        public void InitializeForTest(
            PausePanelView panelView,
            PlayWorldPauseButtonView worldPauseButton,
            IGameFlowStateService flowService)
        {
            _panelView = panelView;
            _worldPauseButton = worldPauseButton;
            _flowService = flowService;
            BindEvents();
            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
                _flowService.StateChanged += HandleStateChanged;
                Synchronize(_flowService.CurrentState);
            }
        }

        public void SetDragSettingsServiceForTest(IDragSettingsService dragSettingsService)
        {
            _dragSettingsService = dragSettingsService;
        }

        private void OnEnable()
        {
            ServiceLocator.Register<IPlayWorldPauseVisualSignalSource>(this);
            BindEvents();

            if (_flowService == null)
            {
                ServiceLocator.TryGet<IGameFlowStateService>(out _flowService);
            }

            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
                _flowService.StateChanged += HandleStateChanged;
                Synchronize(_flowService.CurrentState);
            }
        }

        private void OnDisable()
        {
            FlushDragSettings();
            ServiceLocator.Unregister<IPlayWorldPauseVisualSignalSource>(this);
            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
            }
            UnbindEvents();
        }

        private void OnDestroy()
        {
            FlushDragSettings();
            ServiceLocator.Unregister<IPlayWorldPauseVisualSignalSource>(this);
            if (_flowService != null)
            {
                _flowService.StateChanged -= HandleStateChanged;
            }
            UnbindEvents();
        }

        public bool TryRegisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver)
        {
            if (receiver == null)
            {
                return false;
            }

            if (ReferenceEquals(_activeVisualReceiver, receiver))
            {
                return true;
            }

            if (_activeVisualReceiver != null)
            {
                Debug.LogWarning("[PausePanelController] Cannot register visual receiver: another receiver is already active.", this);
                return false;
            }

            _activeVisualReceiver = receiver;
            return true;
        }

        public void UnregisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver)
        {
            if (ReferenceEquals(_activeVisualReceiver, receiver))
            {
                _activeVisualReceiver = null;
            }
        }

        private void PublishPressFeedback()
        {
            if (_activeVisualReceiver != null)
            {
                _activeVisualReceiver.PlayPressFeedback();
            }
        }

        private void BindEvents()
        {
            if (_worldPauseButton != null)
            {
                _worldPauseButton.Clicked -= HandleWorldPauseClicked;
                _worldPauseButton.Clicked += HandleWorldPauseClicked;
            }

            if (_panelView != null)
            {
                _panelView.ContinueRequested -= HandleContinueRequested;
                _panelView.ContinueRequested += HandleContinueRequested;
                _panelView.RestartRequested -= HandleRestartRequested;
                _panelView.RestartRequested += HandleRestartRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
                _panelView.HomeRequested += HandleHomeRequested;
                _panelView.DragSensitivityChanged -= HandleDragSensitivityChanged;
                _panelView.DragSensitivityChanged += HandleDragSensitivityChanged;
                _panelView.DragSensitivityResetRequested -= HandleDragSensitivityResetRequested;
                _panelView.DragSensitivityResetRequested += HandleDragSensitivityResetRequested;
            }
        }

        private void UnbindEvents()
        {
            if (_worldPauseButton != null)
            {
                _worldPauseButton.Clicked -= HandleWorldPauseClicked;
            }

            if (_panelView != null)
            {
                _panelView.ContinueRequested -= HandleContinueRequested;
                _panelView.RestartRequested -= HandleRestartRequested;
                _panelView.HomeRequested -= HandleHomeRequested;
                _panelView.DragSensitivityChanged -= HandleDragSensitivityChanged;
                _panelView.DragSensitivityResetRequested -= HandleDragSensitivityResetRequested;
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
                case GameFlowStateId.Paused:
                    Time.timeScale = 0f;
                    if (_panelView != null)
                    {
                        _panelView.Show();
                        SyncDragSensitivityToView();
                        _panelView.SetActionsInteractable(!_isActionInFlight);
                    }
                    if (_worldPauseButton != null)
                    {
                        _worldPauseButton.SetInteractable(false);
                    }
                    break;

                case GameFlowStateId.Playing:
                    Time.timeScale = 1f;
                    if (_panelView != null)
                    {
                        _panelView.Hide();
                        _panelView.SetActionsInteractable(true);
                    }
                    if (_worldPauseButton != null && !_isActionInFlight)
                    {
                        _worldPauseButton.SetInteractable(true);
                    }
                    break;

                case GameFlowStateId.RestartingPlay:
                case GameFlowStateId.ReturningToLobby:
                    Time.timeScale = 1f;
                    if (_panelView != null)
                    {
                        _panelView.SetActionsInteractable(false);
                    }
                    if (_worldPauseButton != null)
                    {
                        _worldPauseButton.SetInteractable(false);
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

        public void HandleWorldPauseClicked()
        {
            if (_isActionInFlight || (_panelView != null && _panelView.IsVisible) || (_flowService != null && _flowService.IsTransitioning))
            {
                return;
            }

            PublishPressFeedback();

            if (_flowService != null)
            {
                _ = _flowService.RequestAsync(GameFlowIntent.Pause);
            }
            else
            {
                // Fallback direct visual display if service is absent
                _panelView?.Show();
                SyncDragSensitivityToView();
                _worldPauseButton?.SetInteractable(false);
            }
        }

        public void HandleContinueRequested()
        {
            if (_isActionInFlight || (_flowService != null && _flowService.IsTransitioning))
            {
                return;
            }

            FlushDragSettings();

            if (_flowService != null)
            {
                _ = _flowService.RequestAsync(GameFlowIntent.Resume);
            }
            else
            {
                _panelView?.Hide();
                _worldPauseButton?.SetInteractable(true);
            }
        }

        public async void HandleRestartRequested()
        {
            if (_isActionInFlight || (_flowService != null && _flowService.IsTransitioning))
            {
                return;
            }

            _isActionInFlight = true;
            FlushDragSettings();
            Time.timeScale = 1f;

            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }
            if (_worldPauseButton != null)
            {
                _worldPauseButton.SetInteractable(false);
            }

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
            if (_isActionInFlight || (_flowService != null && _flowService.IsTransitioning))
            {
                return;
            }

            _isActionInFlight = true;
            FlushDragSettings();
            Time.timeScale = 1f;

            if (_panelView != null)
            {
                _panelView.SetActionsInteractable(false);
            }
            if (_worldPauseButton != null)
            {
                _worldPauseButton.SetInteractable(false);
            }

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
                Debug.LogError($"[PausePanelController] Failed to navigate to Lobby: {ex.Message}");
                RestoreInteractableIfAlive();
            }
            finally
            {
                _isActionInFlight = false;
            }
        }

        private IDragSettingsService GetDragSettingsService()
        {
            if (_dragSettingsService == null)
            {
                ServiceLocator.TryGet<IDragSettingsService>(out _dragSettingsService);
            }

            return _dragSettingsService;
        }

        public void SyncDragSensitivityToView()
        {
            if (_panelView == null)
            {
                return;
            }

            IDragSettingsService dragService = GetDragSettingsService();
            if (dragService == null)
            {
                float defaultNormalized = Mathf.InverseLerp(
                    DragSettingsService.DefaultMinSensitivity,
                    DragSettingsService.DefaultMaxSensitivity,
                    DragSettingsService.DefaultSensitivityValue);
                _panelView.SetDragSensitivity(defaultNormalized, DragSettingsService.DefaultSensitivityValue);
                return;
            }

            _panelView.SetDragSensitivity(dragService.NormalizedSensitivity, dragService.DragSensitivity);
        }

        public void FlushDragSettings()
        {
            _dragSettingsService?.Flush();
        }

        private void HandleDragSensitivityChanged(float normalizedValue)
        {
            IDragSettingsService dragService = GetDragSettingsService();
            if (dragService == null)
            {
                return;
            }

            dragService.SetNormalizedSensitivity(normalizedValue);
            _panelView?.SetDragSensitivity(dragService.NormalizedSensitivity, dragService.DragSensitivity);
        }

        private void HandleDragSensitivityResetRequested()
        {
            IDragSettingsService dragService = GetDragSettingsService();
            if (dragService == null)
            {
                return;
            }

            dragService.ResetToDefault();
            _panelView?.SetDragSensitivity(dragService.NormalizedSensitivity, dragService.DragSensitivity);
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
