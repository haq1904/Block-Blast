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

        [Tooltip("Root CanvasGroup managing full-bleed blocking and raycasts.")]
        [SerializeField] private CanvasGroup _overlayCanvasGroup;

        [Tooltip("Full-bleed dimmer image covering the screen.")]
        [SerializeField] private Image _dimmerImage;

        [Tooltip("Visible alpha for the full-bleed dimmer when game over is shown.")]
        [SerializeField, Range(0f, 1f)] private float _dimmerVisibleAlpha = 0.45f;

        [Tooltip("Panel transition view on GameOverCard handling delayed animated fade-in.")]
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
        public CanvasGroup OverlayCanvasGroup => _overlayCanvasGroup;
        public Image DimmerImage => _dimmerImage;
        public float DimmerVisibleAlpha => _dimmerVisibleAlpha;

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
            if (_overlayCanvasGroup == null && _overlayRoot != null)
            {
                _overlayCanvasGroup = _overlayRoot.GetComponent<CanvasGroup>();
            }
            if (_dimmerImage == null && _overlayRoot != null)
            {
                var dimmerTransform = _overlayRoot.transform.Find("Dimmer_FullBleed");
                if (dimmerTransform != null)
                {
                    _dimmerImage = dimmerTransform.GetComponent<Image>();
                }
            }
            if (_transitionView == null && _overlayRoot != null)
            {
                var card = _overlayRoot.transform.Find("SafeArea_GameOver/GameOverCard");
                if (card == null)
                {
                    card = _overlayRoot.transform.Find("GameOverCard");
                }
                if (card != null)
                {
                    _transitionView = card.GetComponent<UIPanelTransitionView>();
                }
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
            UIPanelTransitionView transitionView = null,
            CanvasGroup overlayCanvasGroup = null,
            Image dimmerImage = null)
        {
            _overlayRoot = overlayRoot;
            _tryAgainButton = tryAgainButton;
            _homeButton = homeButton;
            _reviveButton = reviveButton;
            _transitionView = transitionView;
            _overlayCanvasGroup = overlayCanvasGroup;
            _dimmerImage = dimmerImage;
        }

        public void Show()
        {
            if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(true);
            }

            if (_overlayCanvasGroup != null)
            {
                _overlayCanvasGroup.alpha = 1f;
                _overlayCanvasGroup.interactable = true;
                _overlayCanvasGroup.blocksRaycasts = true;
            }

            SetDimmerAlpha(_dimmerVisibleAlpha);

            if (_transitionView != null)
            {
                _transitionView.Show();
            }

            SetActionsInteractable(true);
        }

        public void Hide()
        {
            if (_transitionView != null)
            {
                _transitionView.SetImmediate(false);
            }

            SetDimmerAlpha(0f);

            if (_overlayCanvasGroup != null)
            {
                _overlayCanvasGroup.interactable = false;
                _overlayCanvasGroup.blocksRaycasts = false;
            }

            if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(false);
            }
        }

        private void SetDimmerAlpha(float alpha)
        {
            if (_dimmerImage != null)
            {
                Color c = _dimmerImage.color;
                c.a = alpha;
                _dimmerImage.color = c;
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
