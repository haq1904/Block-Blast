using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Presentation overlay view for Lobby Settings, managing close events, passive slider/toggle controls, and volume sync.
    /// Does not invoke any services, persistence (PlayerPrefs), or gameplay effects directly.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class LobbySettingsOverlayView : LobbyPanelView
    {
        [Header("Canvas & Close Controls")]
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _dimmerButton;

        [Header("Audio")]
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Slider _sfxSlider;

        [Header("Feedback")]
        [SerializeField] private Toggle _vibrationToggle;
        [SerializeField] private Toggle _cameraShakeToggle;

        [Header("Controls")]
        [SerializeField] private Slider _dragSensitivitySlider;
        [SerializeField] private TMP_Text _dragSensitivityValueText;
        [SerializeField] private Button _dragSensitivityResetButton;

        [Header("Version Display")]
        [SerializeField] private TMP_Text _versionText;

        public event Action CloseRequested;
        public event Action<float> MusicVolumeChanged;
        public event Action<float> SfxVolumeChanged;
        public event Action<bool> HapticEnabledChanged;
        public event Action<bool> CameraShakeEnabledChanged;
        public event Action<float> DragSensitivityChanged;
        public event Action DragSensitivityResetRequested;

        public Canvas Canvas => _canvas;
        public Button CloseButton => _closeButton;
        public Button DimmerButton => _dimmerButton;
        public Slider MusicSlider => _musicSlider;
        public Slider SfxSlider => _sfxSlider;
        public Toggle VibrationToggle => _vibrationToggle;
        public Toggle CameraShakeToggle => _cameraShakeToggle;
        public Slider DragSensitivitySlider => _dragSensitivitySlider;
        public TMP_Text DragSensitivityValueText => _dragSensitivityValueText;
        public Button DragSensitivityResetButton => _dragSensitivityResetButton;
        public TMP_Text VersionText => _versionText;

        protected override void Awake()
        {
            base.Awake();

            if (_canvas == null)
            {
                _canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();
            }

            EnsureCameraAssigned();
            InitializeDefaultPresentationState();
            RegisterListeners();
        }

        public override void Show(float duration = 0.25f)
        {
            EnsureCameraAssigned();
            base.Show(duration);
        }

        protected virtual void OnDestroy()
        {
            UnregisterListeners();
            CloseRequested = null;
            MusicVolumeChanged = null;
            SfxVolumeChanged = null;
            HapticEnabledChanged = null;
            CameraShakeEnabledChanged = null;
            DragSensitivityChanged = null;
            DragSensitivityResetRequested = null;
        }

        public void RequestClose()
        {
            HandleCloseRequested();
        }

        public void SetAudioSliderValues(float music, float sfx)
        {
            _musicSlider?.SetValueWithoutNotify(Mathf.Clamp01(music));
            _sfxSlider?.SetValueWithoutNotify(Mathf.Clamp01(sfx));
        }

        public void SetHapticEnabled(bool enabled, bool available = true)
        {
            if (_vibrationToggle != null)
            {
                _vibrationToggle.SetIsOnWithoutNotify(enabled);
                _vibrationToggle.interactable = available;
            }
        }

        public void SetCameraShakeEnabled(bool enabled, bool available = true)
        {
            if (_cameraShakeToggle != null)
            {
                _cameraShakeToggle.SetIsOnWithoutNotify(enabled);
                _cameraShakeToggle.interactable = available;
            }
        }

        public void SetDragSensitivity(float normalizedValue, float sensitivityMultiplier)
        {
            _dragSensitivitySlider?.SetValueWithoutNotify(Mathf.Clamp01(normalizedValue));
            if (_dragSensitivityValueText != null)
            {
                _dragSensitivityValueText.text = $"{sensitivityMultiplier.ToString("0.00", CultureInfo.InvariantCulture)}x";
            }
        }

        public void SetDragControlsForTest(Slider dragSensitivitySlider, TMP_Text dragSensitivityValueText, Button dragSensitivityResetButton)
        {
            UnregisterListeners();
            _dragSensitivitySlider = dragSensitivitySlider;
            _dragSensitivityValueText = dragSensitivityValueText;
            _dragSensitivityResetButton = dragSensitivityResetButton;
            RegisterListeners();
        }

        public void SetFeedbackTogglesForTest(Toggle vibrationToggle, Toggle cameraShakeToggle)
        {
            if (_vibrationToggle != null)
            {
                _vibrationToggle.onValueChanged.RemoveListener(HandleVibrationToggleChanged);
            }
            if (_cameraShakeToggle != null)
            {
                _cameraShakeToggle.onValueChanged.RemoveListener(HandleCameraShakeToggleChanged);
            }

            _vibrationToggle = vibrationToggle;
            _cameraShakeToggle = cameraShakeToggle;

            if (_vibrationToggle != null)
            {
                _vibrationToggle.onValueChanged.AddListener(HandleVibrationToggleChanged);
            }
            if (_cameraShakeToggle != null)
            {
                _cameraShakeToggle.onValueChanged.AddListener(HandleCameraShakeToggleChanged);
            }
        }

        public void SetSlidersForTest(Slider musicSlider, Slider sfxSlider)
        {
            UnregisterListeners();
            _musicSlider = musicSlider;
            _sfxSlider = sfxSlider;
            RegisterListeners();
        }

        public void SetVersionText(TMP_Text versionText)
        {
            _versionText = versionText;
            if (_versionText != null)
            {
                _versionText.text = $"v{Application.version}";
            }
        }

        private void EnsureCameraAssigned()
        {
            if (_canvas != null && _canvas.worldCamera == null)
            {
                var mainCam = Camera.main;
                if (mainCam != null)
                {
                    _canvas.worldCamera = mainCam;
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.planeDistance = 10f;
                }
            }
        }

        private void InitializeDefaultPresentationState()
        {
            if (_versionText != null)
            {
                _versionText.text = $"v{Application.version}";
            }
        }

        private void RegisterListeners()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(HandleCloseRequested);
            }

            if (_dimmerButton != null)
            {
                _dimmerButton.onClick.AddListener(HandleCloseRequested);
            }

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.AddListener(HandleMusicSliderChanged);
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.AddListener(HandleSfxSliderChanged);
            }

            if (_vibrationToggle != null)
            {
                _vibrationToggle.onValueChanged.AddListener(HandleVibrationToggleChanged);
            }

            if (_cameraShakeToggle != null)
            {
                _cameraShakeToggle.onValueChanged.AddListener(HandleCameraShakeToggleChanged);
            }

            if (_dragSensitivitySlider != null)
            {
                _dragSensitivitySlider.onValueChanged.AddListener(HandleDragSensitivitySliderChanged);
            }

            if (_dragSensitivityResetButton != null)
            {
                _dragSensitivityResetButton.onClick.AddListener(HandleDragSensitivityResetClicked);
            }
        }

        private void UnregisterListeners()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(HandleCloseRequested);
            }

            if (_dimmerButton != null)
            {
                _dimmerButton.onClick.RemoveListener(HandleCloseRequested);
            }

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.RemoveListener(HandleMusicSliderChanged);
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.RemoveListener(HandleSfxSliderChanged);
            }

            if (_vibrationToggle != null)
            {
                _vibrationToggle.onValueChanged.RemoveListener(HandleVibrationToggleChanged);
            }

            if (_cameraShakeToggle != null)
            {
                _cameraShakeToggle.onValueChanged.RemoveListener(HandleCameraShakeToggleChanged);
            }

            if (_dragSensitivitySlider != null)
            {
                _dragSensitivitySlider.onValueChanged.RemoveListener(HandleDragSensitivitySliderChanged);
            }

            if (_dragSensitivityResetButton != null)
            {
                _dragSensitivityResetButton.onClick.RemoveListener(HandleDragSensitivityResetClicked);
            }
        }

        private void HandleCloseRequested()
        {
            CloseRequested?.Invoke();
        }

        private void HandleMusicSliderChanged(float value)
        {
            MusicVolumeChanged?.Invoke(value);
        }

        private void HandleSfxSliderChanged(float value)
        {
            SfxVolumeChanged?.Invoke(value);
        }

        private void HandleVibrationToggleChanged(bool value)
        {
            HapticEnabledChanged?.Invoke(value);
        }

        private void HandleCameraShakeToggleChanged(bool value)
        {
            CameraShakeEnabledChanged?.Invoke(value);
        }

        private void HandleDragSensitivitySliderChanged(float normalizedValue)
        {
            DragSensitivityChanged?.Invoke(normalizedValue);
        }

        private void HandleDragSensitivityResetClicked()
        {
            DragSensitivityResetRequested?.Invoke();
        }
    }
}
