using System;
using System.Globalization;
using BlockBlast.Features.UI.Animation;
using TMPro;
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

        [Tooltip("Panel transition view on GameOverCard handling delayed animated fade-in.")]
        [SerializeField] private UIPanelTransitionView _transitionView;

        [Tooltip("Button requesting retry/restart under loading screen.")]
        [SerializeField] private Button _tryAgainButton;

        [Tooltip("Button requesting navigation to Lobby.")]
        [SerializeField] private Button _homeButton;

        [Tooltip("Button requesting rewarded revive to continue the current run.")]
        [SerializeField] private Button _reviveButton;

        [Tooltip("Text displaying the final score achieved in the current run.")]
        [SerializeField] private TMP_Text _scoreValueText;

        [Tooltip("Text displaying the player's all-time best score.")]
        [SerializeField] private TMP_Text _bestValueText;

        [Tooltip("Badge GameObject shown only when the current run exceeds the previous best score.")]
        [SerializeField] private GameObject _newBestBadge;

        public event Action TryAgainRequested;
        public event Action HomeRequested;
        public event Action ReviveRequested;

        public bool IsVisible => _overlayRoot != null && _overlayRoot.activeSelf;
        public Button ReviveButton => _reviveButton;
        public CanvasGroup OverlayCanvasGroup => _overlayCanvasGroup;
        public TMP_Text ScoreValueText => _scoreValueText;
        public TMP_Text BestValueText => _bestValueText;
        public GameObject NewBestBadge => _newBestBadge;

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
            Transform card = ResolveCardTransform();
            if (_transitionView == null && card != null)
            {
                _transitionView = card.GetComponent<UIPanelTransitionView>();
            }
            if (_scoreValueText == null && card != null)
            {
                var scoreValue = card.Find("ScoreCard/Text_ScoreValue");
                if (scoreValue != null)
                {
                    _scoreValueText = scoreValue.GetComponent<TMP_Text>();
                }
            }
            if (_bestValueText == null && card != null)
            {
                var bestValue = card.Find("BestRow/Text_BestValue");
                if (bestValue != null)
                {
                    _bestValueText = bestValue.GetComponent<TMP_Text>();
                }
            }
            if (_newBestBadge == null && card != null)
            {
                var badge = card.Find("ScoreCard/Badge_NewBest");
                if (badge != null)
                {
                    _newBestBadge = badge.gameObject;
                }
            }
        }

        private Transform ResolveCardTransform()
        {
            if (_overlayRoot == null)
            {
                return null;
            }

            var card = _overlayRoot.transform.Find("SafeArea_GameOver/GameOverCard");
            if (card == null)
            {
                card = _overlayRoot.transform.Find("GameOverCard");
            }
            return card;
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
            TMP_Text scoreValueText = null,
            TMP_Text bestValueText = null,
            GameObject newBestBadge = null)
        {
            _overlayRoot = overlayRoot;
            _tryAgainButton = tryAgainButton;
            _homeButton = homeButton;
            _reviveButton = reviveButton;
            _transitionView = transitionView;
            _overlayCanvasGroup = overlayCanvasGroup;
            _scoreValueText = scoreValueText;
            _bestValueText = bestValueText;
            _newBestBadge = newBestBadge;
        }

        public void SetScoreSummary(int currentScore, int bestScore, bool isNewBest)
        {
            int clampedCurrent = Mathf.Max(0, currentScore);
            int clampedBest = Mathf.Max(clampedCurrent, Mathf.Max(0, bestScore));

            if (_scoreValueText != null)
            {
                _scoreValueText.text = clampedCurrent.ToString(CultureInfo.InvariantCulture);
            }

            if (_bestValueText != null)
            {
                _bestValueText.text = clampedBest.ToString(CultureInfo.InvariantCulture);
            }

            if (_newBestBadge != null)
            {
                _newBestBadge.SetActive(isNewBest);
            }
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
