using System;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Pause
{
    [DisallowMultipleComponent]
    public sealed class PausePanelView : MonoBehaviour
    {
        [Tooltip("The root overlay GameObject toggled when pause opens or closes.")]
        [SerializeField] private GameObject _overlayRoot;

        [Tooltip("Button requesting overlay close and resume.")]
        [SerializeField] private Button _continueButton;

        [Tooltip("Button requesting restart of Play scene.")]
        [SerializeField] private Button _restartButton;

        [Tooltip("Button requesting navigation to Lobby.")]
        [SerializeField] private Button _homeButton;

        [Tooltip("Optional close button (X).")]
        [SerializeField] private Button _closeButton;

        public event Action ContinueRequested;
        public event Action RestartRequested;
        public event Action HomeRequested;

        public bool IsVisible => _overlayRoot != null && _overlayRoot.activeSelf;

        private void Awake()
        {
            if (_overlayRoot == null)
            {
                _overlayRoot = gameObject;
            }
        }

        private void OnEnable()
        {
            if (_continueButton != null) _continueButton.onClick.AddListener(HandleContinueClicked);
            if (_restartButton != null) _restartButton.onClick.AddListener(HandleRestartClicked);
            if (_homeButton != null) _homeButton.onClick.AddListener(HandleHomeClicked);
            if (_closeButton != null) _closeButton.onClick.AddListener(HandleContinueClicked);
        }

        private void OnDisable()
        {
            if (_continueButton != null) _continueButton.onClick.RemoveListener(HandleContinueClicked);
            if (_restartButton != null) _restartButton.onClick.RemoveListener(HandleRestartClicked);
            if (_homeButton != null) _homeButton.onClick.RemoveListener(HandleHomeClicked);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleContinueClicked);
        }

        public void ConfigureForTest(
            GameObject overlayRoot,
            Button continueButton,
            Button restartButton,
            Button homeButton,
            Button closeButton = null)
        {
            _overlayRoot = overlayRoot;
            _continueButton = continueButton;
            _restartButton = restartButton;
            _homeButton = homeButton;
            _closeButton = closeButton;
        }

        public void Show()
        {
            if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(true);
            }
            SetActionsInteractable(true);
        }

        public void Hide()
        {
            if (_overlayRoot != null)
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
    }
}
