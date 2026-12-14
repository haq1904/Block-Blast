using System;
using System.Globalization;
using BlockBlast.Features.UI.Animation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Pause
{
    [DisallowMultipleComponent]
    public sealed class PausePanelView : MonoBehaviour
    {
        [Tooltip("The root overlay GameObject toggled when pause opens or closes.")]
        [SerializeField] private GameObject _overlayRoot;

        [Tooltip("Optional panel transition view handling animated fade-in and fade-out.")]
        [SerializeField] private UIPanelTransitionView _transitionView;

        [Tooltip("Button requesting overlay close and resume.")]
        [SerializeField] private Button _continueButton;

        [Tooltip("Button requesting restart of Play scene.")]
        [SerializeField] private Button _restartButton;

        [Tooltip("Button requesting navigation to Lobby.")]
        [SerializeField] private Button _homeButton;

        [Tooltip("Optional close button (X).")]
        [SerializeField] private Button _closeButton;

        [Header("Controls")]
        [Tooltip("Slider adjusting shape drag sensitivity multiplier.")]
        [SerializeField] private Slider _dragSensitivitySlider;

        [Tooltip("Text readout displaying the active drag sensitivity multiplier.")]
        [SerializeField] private TMP_Text _dragSensitivityValueText;

        [Tooltip("Button resetting drag sensitivity back to 1.00x.")]
        [SerializeField] private Button _dragSensitivityResetButton;

        public event Action ContinueRequested;
        public event Action RestartRequested;
        public event Action HomeRequested;
        public event Action<float> DragSensitivityChanged;
        public event Action DragSensitivityResetRequested;

        public bool IsVisible => _overlayRoot != null && _overlayRoot.activeSelf;
        public Slider DragSensitivitySlider => _dragSensitivitySlider;
        public TMP_Text DragSensitivityValueText => _dragSensitivityValueText;
        public Button DragSensitivityResetButton => _dragSensitivityResetButton;

        public UIPanelTransitionView TransitionView
        {
            get => _transitionView;
            set => _transitionView = value;
        }

        private void Awake()
        {
            if (_overlayRoot == null)
            {
                _overlayRoot = gameObject;
            }
            if (_transitionView == null && _overlayRoot != null)
            {
                _transitionView = _overlayRoot.GetComponent<UIPanelTransitionView>();
            }
        }

        private void OnEnable()
        {
            if (_continueButton != null) _continueButton.onClick.AddListener(HandleContinueClicked);
            if (_restartButton != null) _restartButton.onClick.AddListener(HandleRestartClicked);
            if (_homeButton != null) _homeButton.onClick.AddListener(HandleHomeClicked);
            if (_closeButton != null) _closeButton.onClick.AddListener(HandleContinueClicked);
            if (_dragSensitivitySlider != null) _dragSensitivitySlider.onValueChanged.AddListener(HandleDragSensitivitySliderChanged);
            if (_dragSensitivityResetButton != null) _dragSensitivityResetButton.onClick.AddListener(HandleDragSensitivityResetClicked);
        }

        private void OnDisable()
        {
            if (_continueButton != null) _continueButton.onClick.RemoveListener(HandleContinueClicked);
            if (_restartButton != null) _restartButton.onClick.RemoveListener(HandleRestartClicked);
            if (_homeButton != null) _homeButton.onClick.RemoveListener(HandleHomeClicked);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleContinueClicked);
            if (_dragSensitivitySlider != null) _dragSensitivitySlider.onValueChanged.RemoveListener(HandleDragSensitivitySliderChanged);
            if (_dragSensitivityResetButton != null) _dragSensitivityResetButton.onClick.RemoveListener(HandleDragSensitivityResetClicked);
        }

        private void OnDestroy()
        {
            ContinueRequested = null;
            RestartRequested = null;
            HomeRequested = null;
            DragSensitivityChanged = null;
            DragSensitivityResetRequested = null;
        }

        public void ConfigureDragControlsForTest(
            Slider dragSensitivitySlider,
            TMP_Text dragSensitivityValueText,
            Button dragSensitivityResetButton)
        {
            if (_dragSensitivitySlider != null)
            {
                _dragSensitivitySlider.onValueChanged.RemoveListener(HandleDragSensitivitySliderChanged);
            }

            if (_dragSensitivityResetButton != null)
            {
                _dragSensitivityResetButton.onClick.RemoveListener(HandleDragSensitivityResetClicked);
            }

            _dragSensitivitySlider = dragSensitivitySlider;
            _dragSensitivityValueText = dragSensitivityValueText;
            _dragSensitivityResetButton = dragSensitivityResetButton;

            if (isActiveAndEnabled)
            {
                if (_dragSensitivitySlider != null)
                {
                    _dragSensitivitySlider.onValueChanged.AddListener(HandleDragSensitivitySliderChanged);
                }

                if (_dragSensitivityResetButton != null)
                {
                    _dragSensitivityResetButton.onClick.AddListener(HandleDragSensitivityResetClicked);
                }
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

        public void ConfigureForTest(
            GameObject overlayRoot,
            Button continueButton,
            Button restartButton,
            Button homeButton,
            Button closeButton = null,
            UIPanelTransitionView transitionView = null)
        {
            _overlayRoot = overlayRoot;
            _continueButton = continueButton;
            _restartButton = restartButton;
            _homeButton = homeButton;
            _closeButton = closeButton;
            _transitionView = transitionView;
        }

        public void Show()
        {
            if (_transitionView != null)
            {
                _transitionView.Show();
            }
            else if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(true);
            }
            SetActionsInteractable(true);
        }

        public void Hide()
        {
            if (_transitionView != null)
            {
                _transitionView.Hide();
            }
            else if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(false);
            }
        }

        public void SetActionsInteractable(bool interactable)
        {
            if (_continueButton != null) _continueButton.interactable = interactable;
            if (_restartButton != null) _restartButton.interactable = interactable;
            if (_homeButton != null) _homeButton.interactable = interactable;
            if (_closeButton != null) _closeButton.interactable = interactable;
            if (_dragSensitivitySlider != null) _dragSensitivitySlider.interactable = interactable;
            if (_dragSensitivityResetButton != null) _dragSensitivityResetButton.interactable = interactable;
        }

        private void HandleContinueClicked()
        {
            ContinueRequested?.Invoke();
        }

        private void HandleRestartClicked()
        {
            RestartRequested?.Invoke();
        }

        private void HandleHomeClicked()
        {
            HomeRequested?.Invoke();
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
