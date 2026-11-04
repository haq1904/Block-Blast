using System;
using BlockBlast.Features.UI.Animation;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.GameOver
{
    [DisallowMultipleComponent]
    public sealed class GameOverPanelView : MonoBehaviour
    {
        [Tooltip("The root overlay GameObject toggled when game over opens or closes.")]
        [SerializeField] private GameObject _overlayRoot;

        [Tooltip("Optional panel transition view handling animated fade-in.")]
        [SerializeField] private UIPanelTransitionView _transitionView;

        [Tooltip("Button requesting retry/restart under loading screen.")]
        [SerializeField] private Button _tryAgainButton;

        [Tooltip("Button requesting navigation to Lobby.")]
        [SerializeField] private Button _homeButton;

        [Tooltip("Button requesting rewarded revive to continue the current run.")]
        [SerializeField] private Button _reviveButton;

        public event Action TryAgainRequested;
        public event Action HomeRequested;
        public event Action ReviveRequested;

        public bool IsVisible => _overlayRoot != null && _overlayRoot.activeSelf;
        public Button ReviveButton => _reviveButton;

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
            if (_tryAgainButton != null)
            {
                _tryAgainButton.onClick.AddListener(HandleTryAgainClicked);
            }
            if (_homeButton != null)
            {
                _homeButton.onClick.AddListener(HandleHomeClicked);
            }
            if (_reviveButton != null)
            {
                _reviveButton.onClick.AddListener(HandleReviveClicked);
            }
        }

        private void OnDisable()
        {
            if (_tryAgainButton != null)
            {
                _tryAgainButton.onClick.RemoveListener(HandleTryAgainClicked);
            }
            if (_homeButton != null)
            {
                _homeButton.onClick.RemoveListener(HandleHomeClicked);
            }
            if (_reviveButton != null)
            {
                _reviveButton.onClick.RemoveListener(HandleReviveClicked);
            }
        }

        public void ConfigureForTest(
            GameObject overlayRoot,
            Button tryAgainButton,
            Button homeButton,
            Button reviveButton = null,
            UIPanelTransitionView transitionView = null)
        {
            _overlayRoot = overlayRoot;
            _tryAgainButton = tryAgainButton;
            _homeButton = homeButton;
            _reviveButton = reviveButton;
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
                _transitionView.SetImmediate(false);
            }
            else if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(false);
            }
        }

        public void SetReviveAvailable(bool available)
        {
            if (_reviveButton != null)
            {
                _reviveButton.gameObject.SetActive(available);
                _reviveButton.interactable = available;
            }
        }

        public void SetActionsInteractable(bool interactable)
        {
            if (_tryAgainButton != null)
            {
                _tryAgainButton.interactable = interactable;
            }
            if (_homeButton != null)
            {
                _homeButton.interactable = interactable;
            }
            if (_reviveButton != null)
            {
                _reviveButton.interactable = interactable;
            }
        }

        private void HandleTryAgainClicked()
        {
            TryAgainRequested?.Invoke();
        }

        private void HandleHomeClicked()
        {
            HomeRequested?.Invoke();
        }

        private void HandleReviveClicked()
        {
            ReviveRequested?.Invoke();
        }
    }
}
