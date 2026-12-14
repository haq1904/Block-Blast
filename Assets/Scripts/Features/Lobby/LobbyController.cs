using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.BlockSystem;
using BlockBlast.Features.Feedback;
using BlockBlast.Features.Feedback.Audio;
using BlockBlast.Features.GameFlow.Audio;
using BlockBlast.Features.GameFlow.Camera;
using BlockBlast.Features.GameFlow.State;
using BlockBlast.Features.Lobby.GameCenter;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Master controller for the Lobby scene, managing 3D prop buttons, UI presentation routing, and transition to PlayScene.
    /// Owner of UI open/close state and world button interaction locks.
    /// </summary>
    public sealed partial class LobbyController : MonoBehaviour
    {
        [Header("UI Router")]
        [SerializeField] private LobbyUiRouterView _uiRouter;

        [Header("3D World Buttons")]
        [Tooltip("The four 3D interactive prop buttons in Lobby scene.")]
        [SerializeField] private LobbyWorldButtonView[] _worldButtons;

        private IGameFlowStateService _flowService;
        private IAudioVolumeSettingsService _audioVolumeSettingsService;
        private IFeedbackSettingsService _feedbackSettingsService;
        private bool _playRequested;
        private bool _isBound;
        private bool _hasBoundValidButtons;
        private bool _ownsInitialWorldButtonGate;
        private CancellationTokenSource _destroyCts;

        public LobbyUiRouterView UiRouter
        {
            get => _uiRouter;
            set => _uiRouter = value;
        }

        public LobbySettingsOverlayView SettingsOverlay
        {
            get => _uiRouter != null ? _uiRouter.SettingsOverlay : null;
            set
            {
                if (_uiRouter != null)
                {
                    _uiRouter.SetReferencesForTest(_uiRouter.CustomizationOverlay, _uiRouter.GameCenterPanel, value);
                }
            }
        }

        public LobbyWorldCustomizationOverlayView WorldCustomizationOverlay
        {
            get => _uiRouter != null ? _uiRouter.CustomizationOverlay : null;
            set
            {
                if (_uiRouter != null)
                {
                    _uiRouter.SetReferencesForTest(value, _uiRouter.GameCenterPanel, _uiRouter.SettingsOverlay);
                }
            }
        }

        public LobbyGameCenterPanelView GameCenterPanel
        {
            get => _uiRouter != null ? _uiRouter.GameCenterPanel : null;
            set
            {
                if (_uiRouter != null)
                {
                    _uiRouter.SetReferencesForTest(_uiRouter.CustomizationOverlay, value, _uiRouter.SettingsOverlay);
                }
            }
        }

        public LobbyWorldButtonView[] WorldButtons
        {
            get => _worldButtons;
            set => _worldButtons = value;
        }

        private void Awake()
        {
            ServiceLocator.TryGet<IGameFlowStateService>(out _flowService);
            ServiceLocator.TryGet<IAudioVolumeSettingsService>(out _audioVolumeSettingsService);
            ServiceLocator.TryGet<IFeedbackSettingsService>(out _feedbackSettingsService);
            ServiceLocator.TryGet<IDragSettingsService>(out _dragSettingsService);

            if (_uiRouter != null)
            {
                _uiRouter.InitializeHidden();
            }

            if (_worldButtons != null && _worldButtons.Length > 0)
            {
                ValidateWorldButtons();
            }
        }

        public bool ValidateWorldButtons(bool isEditorValidation = false, bool requireEnabled = true, bool logFailure = true)
        {
            return ValidateWorldButtons(_worldButtons, requireEnabled, logFailure, isEditorValidation);
        }

        public bool ValidateWorldButtons(IReadOnlyList<LobbyWorldButtonView> buttons, bool requireEnabled = true, bool logFailure = true, bool isEditorValidation = false)
        {
            if (buttons == null || buttons.Count == 0)
            {
                if (isEditorValidation)
                {
                    return true;
                }

                if (logFailure)
                {
                    LogValidation("[LobbyController] _worldButtons must contain exactly 4 prop buttons.", isEditorValidation);
                }
                return false;
            }

            if (buttons.Count != 4)
            {
                if (logFailure)
                {
                    LogValidation("[LobbyController] _worldButtons must contain exactly 4 prop buttons.", isEditorValidation);
                }
                return false;
            }

            var uniqueViews = new HashSet<LobbyWorldButtonView>();
            var uniqueActions = new HashSet<LobbyWorldButtonAction>();
            int expectedLayer = LayerMask.NameToLayer("LobbyInteractable");
            if (expectedLayer < 0)
            {
                if (logFailure)
                {
                    LogValidation("[LobbyController] Required layer 'LobbyInteractable' is missing.", isEditorValidation);
                }
                return false;
            }

            for (int i = 0; i < buttons.Count; i++)
            {
                var btn = buttons[i];
                if (btn == null)
                {
                    if (logFailure) LogValidation($"[LobbyController] World button at index {i} is null.", isEditorValidation);
                    return false;
                }

                if (!uniqueViews.Add(btn))
                {
                    if (logFailure) LogValidation($"[LobbyController] Duplicate button view reference '{btn.name}' at index {i}.", isEditorValidation);
                    return false;
                }

                if (!uniqueActions.Add(btn.Action))
                {
                    if (logFailure) LogValidation($"[LobbyController] Duplicate action '{btn.Action}' found on world button '{btn.name}'.", isEditorValidation);
                    return false;
                }

                if (btn.HitCollider == null)
                {
                    if (logFailure) LogValidation($"[LobbyController] World button '{btn.name}' is missing a Collider.", isEditorValidation);
                    return false;
                }

                if (btn.HitCollider.gameObject != btn.gameObject)
                {
                    if (logFailure) LogValidation($"[LobbyController] World button '{btn.name}' collider belongs to another GameObject ('{btn.HitCollider.gameObject.name}').", isEditorValidation);
                    return false;
                }

                if (requireEnabled && !btn.HitCollider.enabled)
                {
                    if (logFailure) LogValidation($"[LobbyController] World button '{btn.name}' collider is disabled.", isEditorValidation);
                    return false;
                }

                if (btn.gameObject.layer != expectedLayer)
                {
                    if (logFailure) LogValidation($"[LobbyController] World button '{btn.name}' is on layer '{LayerMask.LayerToName(btn.gameObject.layer)}', expected 'LobbyInteractable'.", isEditorValidation);
                    return false;
                }
            }

            if (!uniqueActions.Contains(LobbyWorldButtonAction.Play) ||
                !uniqueActions.Contains(LobbyWorldButtonAction.Customization) ||
                !uniqueActions.Contains(LobbyWorldButtonAction.GameCenter) ||
                !uniqueActions.Contains(LobbyWorldButtonAction.Settings))
            {
                if (logFailure) LogValidation("[LobbyController] _worldButtons must contain actions: Play, Customization, GameCenter, and Settings.", isEditorValidation);
                return false;
            }

            return true;
        }

        public bool ValidateButtonsList(IReadOnlyList<LobbyWorldButtonView> buttons, bool isEditorValidation = false, bool requireEnabled = true, bool logFailure = true)
        {
            return ValidateWorldButtons(buttons, requireEnabled, logFailure, isEditorValidation);
        }

        public void BindWorldButtonClicks(IReadOnlyList<LobbyWorldButtonView> buttons)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i] != null)
                {
                    buttons[i].Clicked -= OnWorldButtonClicked;
                    buttons[i].Clicked += OnWorldButtonClicked;
                }
            }
        }

        public void UnbindWorldButtonClicks(IReadOnlyList<LobbyWorldButtonView> buttons)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i] != null)
                {
                    buttons[i].Clicked -= OnWorldButtonClicked;
                }
            }
        }

        private void LogValidation(string message, bool isEditorValidation)
        {
            if (isEditorValidation)
            {
                Debug.LogWarning(message, this);
            }
            else
            {
                Debug.LogError(message, this);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ValidateWorldButtons(isEditorValidation: true);
        }
#endif

        private void OnEnable()
        {
            _destroyCts?.Dispose();
            _destroyCts = new CancellationTokenSource();

            ServiceLocator.Register<ILobbyWorldVisualSignalSource>(this);
            ServiceLocator.Register<ILobbyPlayTransitionParticipant>(this);
            ResetVisualReceiverImmediate();

            BindViews();

            if (_hasBoundValidButtons && _destroyCts != null)
            {
                _ = GateWorldButtonsUntilNavigationIdleAsync(_destroyCts.Token);
            }
        }

        private void Start()
        {
            if (ServiceLocator.TryGet<IWorldCameraTransitionService>(out var cameraService))
            {
                cameraService.SnapToLobby();
            }

            if (ServiceLocator.TryGet<IGameMusicService>(out var musicService))
            {
                musicService.PlayLobby();
            }
        }

        private void BindViews()
        {
            if (_isBound) return;
            _isBound = true;

            BindStaticViews();

            if (_worldButtons != null && _worldButtons.Length > 0)
            {
                if (ValidateWorldButtons(requireEnabled: !_hasBoundValidButtons, logFailure: true))
                {
                    BindWorldButtonClicks(_worldButtons);
                    _hasBoundValidButtons = true;
                }
            }
        }

        private void BindStaticViews()
        {
            if (_uiRouter != null)
            {
                var customization = _uiRouter.CustomizationOverlay;
                if (customization != null)
                {
                    customization.CloseRequested -= CloseActiveLobbyUi;
                    customization.CloseRequested += CloseActiveLobbyUi;
                }

                var gameCenter = _uiRouter.GameCenterPanel;
                if (gameCenter != null)
                {
                    gameCenter.BackRequested -= CloseActiveLobbyUi;
                    gameCenter.BackRequested += CloseActiveLobbyUi;
                }

                var settings = _uiRouter.SettingsOverlay;
                if (settings != null)
                {
                    settings.CloseRequested -= CloseActiveLobbyUi;
                    settings.CloseRequested += CloseActiveLobbyUi;
                    settings.MusicVolumeChanged -= HandleMusicVolumeChanged;
                    settings.MusicVolumeChanged += HandleMusicVolumeChanged;
                    settings.SfxVolumeChanged -= HandleSfxVolumeChanged;
                    settings.SfxVolumeChanged += HandleSfxVolumeChanged;
                    settings.HapticEnabledChanged -= HandleHapticEnabledChanged;
                    settings.HapticEnabledChanged += HandleHapticEnabledChanged;
                    settings.CameraShakeEnabledChanged -= HandleCameraShakeEnabledChanged;
                    settings.CameraShakeEnabledChanged += HandleCameraShakeEnabledChanged;
                    settings.DragSensitivityChanged -= HandleDragSensitivityChanged;
                    settings.DragSensitivityChanged += HandleDragSensitivityChanged;
                    settings.DragSensitivityResetRequested -= HandleDragSensitivityResetRequested;
                    settings.DragSensitivityResetRequested += HandleDragSensitivityResetRequested;
                }
            }

            SyncAudioSettingsFromService();
            SyncFeedbackSettingsToView();
            SyncDragSettingsFromService();
        }

        private void UnbindViews()
        {
            if (!_isBound) return;
            _isBound = false;

            if (_uiRouter != null)
            {
                var customization = _uiRouter.CustomizationOverlay;
                if (customization != null)
                {
                    customization.CloseRequested -= CloseActiveLobbyUi;
                }

                var gameCenter = _uiRouter.GameCenterPanel;
                if (gameCenter != null)
                {
                    gameCenter.BackRequested -= CloseActiveLobbyUi;
                }

                var settings = _uiRouter.SettingsOverlay;
                if (settings != null)
                {
                    settings.CloseRequested -= CloseActiveLobbyUi;
                    settings.MusicVolumeChanged -= HandleMusicVolumeChanged;
                    settings.SfxVolumeChanged -= HandleSfxVolumeChanged;
                    settings.HapticEnabledChanged -= HandleHapticEnabledChanged;
                    settings.CameraShakeEnabledChanged -= HandleCameraShakeEnabledChanged;
                    settings.DragSensitivityChanged -= HandleDragSensitivityChanged;
                    settings.DragSensitivityResetRequested -= HandleDragSensitivityResetRequested;
                }
            }

            UnbindWorldButtonClicks(_worldButtons);
        }

        private void OnWorldButtonClicked(LobbyWorldButtonAction action)
        {
            if (_playRequested) return;

            PublishPressFeedback(action);

            switch (action)
            {
                case LobbyWorldButtonAction.Play:
                    _ = RequestPlayAsync(isWorldPlay: true);
                    break;
                case LobbyWorldButtonAction.Customization:
                    OpenCustomization();
                    break;
                case LobbyWorldButtonAction.GameCenter:
                    OpenGameCenter();
                    break;
                case LobbyWorldButtonAction.Settings:
                    OpenSettings();
                    break;
            }
        }

        public void OpenCustomization()
        {
            if (_playRequested) return;
            if (_uiRouter == null || !_uiRouter.IsConfigured)
            {
                Debug.LogError("[LobbyController] Cannot open Customization: LobbyUiRouterView is not configured.", this);
                return;
            }

            _uiRouter.ShowCustomization();
            SetWorldButtonsInteractable(false);
        }

        public void OpenGameCenter()
        {
            if (_playRequested) return;
            if (_uiRouter == null || !_uiRouter.IsConfigured)
            {
                Debug.LogError("[LobbyController] Cannot open Game Center: LobbyUiRouterView is not configured.", this);
                return;
            }

            _uiRouter.ShowGameCenter();
            SetWorldButtonsInteractable(false);
        }

        public void OpenSettings()
        {
            if (_playRequested) return;
            if (_uiRouter == null || !_uiRouter.IsConfigured)
            {
                Debug.LogError("[LobbyController] Cannot open Settings: LobbyUiRouterView is not configured.", this);
                return;
            }

            SyncAudioSettingsFromService();
            SyncFeedbackSettingsToView();
            SyncDragSettingsFromService();
            _uiRouter.ShowSettings();
            SetWorldButtonsInteractable(false);
        }

        public void CloseActiveLobbyUi()
        {
            FlushAudioSettings();
            FlushFeedbackSettings();
            FlushDragSettings();

            if (_uiRouter != null)
            {
                _uiRouter.HideAll();
            }

            if (!_playRequested)
            {
                SetWorldButtonsInteractable(true);
            }
        }

        private void SetWorldButtonsInteractable(bool interactable)
        {
            if (_worldButtons != null)
            {
                for (int i = 0; i < _worldButtons.Length; i++)
                {
                    if (_worldButtons[i] != null)
                    {
                        _worldButtons[i].SetInteractable(interactable);
                    }
                }
            }
        }

        private async Task GateWorldButtonsUntilNavigationIdleAsync(CancellationToken cancellationToken)
        {
            if (_flowService == null && !ServiceLocator.TryGet<IGameFlowStateService>(out _flowService))
            {
                return;
            }

            if (!_flowService.IsTransitioning)
            {
                return;
            }

            _ownsInitialWorldButtonGate = true;
            SetWorldButtonsInteractable(false);

            try
            {
                while (_flowService != null && _flowService.IsTransitioning)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Yield();
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (_ownsInitialWorldButtonGate)
            {
                _ownsInitialWorldButtonGate = false;
                if (!cancellationToken.IsCancellationRequested && this != null && isActiveAndEnabled && !_playRequested)
                {
                    SetWorldButtonsInteractable(true);
                }
            }
        }

        private void OnDisable()
        {
            ServiceLocator.Unregister<ILobbyWorldVisualSignalSource>(this);
            ServiceLocator.Unregister<ILobbyPlayTransitionParticipant>(this);
            ResetVisualReceiverImmediate();

            FlushAudioSettings();
            FlushFeedbackSettings();
            FlushDragSettings();

            _destroyCts?.Cancel();
            _destroyCts?.Dispose();
            _destroyCts = null;

            if (_ownsInitialWorldButtonGate)
            {
                _ownsInitialWorldButtonGate = false;
                if (!_playRequested)
                {
                    SetWorldButtonsInteractable(true);
                }
            }

            UnbindViews();
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<ILobbyWorldVisualSignalSource>(this);
            ServiceLocator.Unregister<ILobbyPlayTransitionParticipant>(this);
            ResetVisualReceiverImmediate();

            FlushAudioSettings();
            FlushFeedbackSettings();
            FlushDragSettings();

            _destroyCts?.Cancel();
            _destroyCts?.Dispose();
            _destroyCts = null;

            if (_ownsInitialWorldButtonGate)
            {
                _ownsInitialWorldButtonGate = false;
            }

            UnbindViews();
        }
    }
}
