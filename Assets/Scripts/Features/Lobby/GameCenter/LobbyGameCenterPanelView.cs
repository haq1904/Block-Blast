using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby.GameCenter
{
    [Serializable]
    public sealed class RecentGameBarBinding
    {
        private static readonly Color PeakBarColor = new Color(0.925f, 0.333f, 0.278f, 1f);
        private static readonly Color NormalBarColor = new Color(1.0f, 0.824f, 0.235f, 1f);
        private static readonly Color PeakLabelColor = new Color(0.851f, 0.243f, 0.188f, 1f);
        private static readonly Color NormalLabelColor = new Color(0.361f, 0.212f, 0.145f, 1f);

        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private RectTransform _fillBar;
        [SerializeField] private Image _fillImage;

        public TMP_Text ScoreText => _scoreText;
        public RectTransform FillBar => _fillBar;

        public RecentGameBarBinding() { }

        public RecentGameBarBinding(TMP_Text scoreText, RectTransform fillBar, Image fillImage = null)
        {
            _scoreText = scoreText;
            _fillBar = fillBar;
            _fillImage = fillImage;
        }

        public void Bind(RecentGameBarViewData data)
        {
            if (_scoreText != null)
            {
                _scoreText.text = data.Label;
                _scoreText.color = data.IsPeak ? PeakLabelColor : NormalLabelColor;
            }

            float fill = Mathf.Clamp01(data.NormalizedFill);
            if (_fillBar != null)
            {
                _fillBar.gameObject.SetActive(fill > 0f);
                var minAnchor = _fillBar.anchorMin;
                minAnchor.y = 0f;
                _fillBar.anchorMin = minAnchor;
                var maxAnchor = _fillBar.anchorMax;
                maxAnchor.y = fill;
                _fillBar.anchorMax = maxAnchor;
                _fillBar.offsetMin = new Vector2(_fillBar.offsetMin.x, 0f);
                _fillBar.offsetMax = new Vector2(_fillBar.offsetMax.x, 0f);
                if (_fillImage == null)
                {
                    _fillImage = _fillBar.GetComponent<Image>();
                }
            }

            if (_fillImage != null)
            {
                _fillImage.enabled = fill > 0f;
                _fillImage.color = data.IsPeak ? PeakBarColor : NormalBarColor;
            }
        }
    }

    public enum GameCenterTab
    {
        Stats = 0,
        Achievements = 1
    }

    /// <summary>
    /// Presentation view component for the Player Center panel in Lobby.
    /// Exposes navigation events, manages panel visibility lifecycle,
    /// and renders presentation DTOs without touching networking or persistence.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed partial class LobbyGameCenterPanelView : LobbyPanelView
    {
        [Header("Controls")]
        [Tooltip("Header close button to return to Lobby home.")]
        [SerializeField] private Button _backButton;

        [Tooltip("Full-screen transparent dimmer button closing the panel on outside tap.")]
        [SerializeField] private Button _dimmerButton;

        [Header("Tabs & Scroll Views")]
        [SerializeField] private Button _statsTabButton;
        [SerializeField] private Button _achievementsTabButton;
        [SerializeField] private Image _statsTabBackground;
        [SerializeField] private Image _achievementsTabBackground;
        [SerializeField] private TMP_Text _statsTabLabel;
        [SerializeField] private TMP_Text _achievementsTabLabel;
        [SerializeField] private TMP_Text _achievementsTabCountText;
        [SerializeField] private Image _achievementsTabCountBadgeImage;
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;
        [SerializeField] private GameObject _statsTabContent;
        [SerializeField] private GameObject _achievementsTabContent;
        [SerializeField] private ScrollRect _statsScrollRect;
        [SerializeField] private ScrollRect _achievementsScrollRect;

        [Header("Overview Stats")]
        [SerializeField] private TMP_Text _bestScoreText;
        [SerializeField] private TMP_Text _avgScoreText;
        [SerializeField] private TMP_Text _totalGamesText;
        [SerializeField] private TMP_Text _totalLinesText;
        [SerializeField] private TMP_Text _totalBlocksText;
        [SerializeField] private TMP_Text _bestComboText;

        [Header("Weekly")]
        [SerializeField] private TMP_Text _thisWeekScoreText;
        [SerializeField] private TMP_Text _lastWeekScoreText;
        [SerializeField] private GameObject _performanceTrendBadgeRoot;
        [SerializeField] private Image _performanceTrendBadgeImage;
        [SerializeField] private TMP_Text _performanceTrendText;

        [Header("Core Stats")]
        [SerializeField] private TMP_Text _linesPerGameText;
        [SerializeField] private TMP_Text _linesPerBlockText;

        [Header("Recent Games (7 slots)")]
        [SerializeField] private TMP_Text _recentInsightText;
        [SerializeField] private RecentGameBarBinding[] _recentBars;

        [Header("Highlights (up to 2 cards)")]
        [SerializeField] private GameObject _highlight1Card;
        [SerializeField] private Image _highlight1IconImage;
        [SerializeField] private TMP_Text _highlight1Title;
        [SerializeField] private TMP_Text _highlight1Desc;
        [SerializeField] private GameObject _highlight2Card;
        [SerializeField] private Image _highlight2IconImage;
        [SerializeField] private TMP_Text _highlight2Title;
        [SerializeField] private TMP_Text _highlight2Desc;
        [SerializeField] private Sprite _highlightStarIcon;
        [SerializeField] private Sprite _highlightLightningIcon;
        [SerializeField] private Sprite _highlightTrophyIcon;

        [Header("Achievements Data-Driven")]
        [SerializeField] private TMP_Text _achievementSummaryCountText;
        [SerializeField] private TMP_Text _achievementSummaryPercentText;
        [SerializeField] private RectTransform _achievementSummaryFillBar;
        [SerializeField] private Sprite _achievementStarIcon;
        [SerializeField] private Sprite _achievementCalendarIcon;
        [SerializeField] private Sprite _achievementBlocksIcon;
        [SerializeField] private Sprite _achievementTrophyIcon;
        [SerializeField] private Transform _achievementRowsContainer;
        [SerializeField] private AchievementRowView _achievementRowTemplate;

        [Header("Status")]
        [SerializeField] private GameObject _syncStatusBadgeRoot;
        [SerializeField] private Image _syncStatusBadgeImage;
        [SerializeField] private Image _syncStatusDotImage;
        [SerializeField] private TMP_Text _statusText;

        private static readonly Color ActiveTabBgColor = Color.white;
        private static readonly Color InactiveTabTransparentColor = new Color(1f, 1f, 1f, 0f);
        private static readonly Color ActiveTabTextColor = new Color(0.314f, 0.173f, 0.118f, 1f);
        private static readonly Color InactiveTabTextColor = new Color(0.604f, 0.380f, 0.275f, 1f);
        private static readonly Color ActiveCountBadgeBgColor = new Color(0.976f, 0.945f, 0.859f, 1f);
        private static readonly Color InactiveCountBadgeBgColor = new Color(0.902f, 0.812f, 0.686f, 1f);
        private static readonly Color InactiveCountTextColor = new Color(0.486f, 0.302f, 0.212f, 1f);

        private bool _isOpened;
        private GameCenterTab _activeTab = GameCenterTab.Stats;
        private readonly List<AchievementRowView> _spawnedAchievementRows = new List<AchievementRowView>();

        public GameCenterViewData LastRenderedData { get; private set; }

        public event Action BackRequested;
        public event Action Opened;
        public event Action Closed;

        public Button BackButton
        {
            get => _backButton;
            set
            {
                if (_backButton != null)
                {
                    _backButton.onClick.RemoveListener(HandleBackClicked);
                }
                _backButton = value;
                if (_backButton != null)
                {
                    _backButton.onClick.RemoveListener(HandleBackClicked);
                    _backButton.onClick.AddListener(HandleBackClicked);
                }
            }
        }

        public Button DimmerButton => _dimmerButton;
        public Button StatsTabButton => _statsTabButton;
        public Button AchievementsTabButton => _achievementsTabButton;
        public TMP_Text AchievementsTabCountText => _achievementsTabCountText;
        public ScrollRect StatsScrollRect => _statsScrollRect;
        public ScrollRect AchievementsScrollRect => _achievementsScrollRect;
        public GameObject SyncStatusBadgeRoot => _syncStatusBadgeRoot;
        public GameCenterTab ActiveTab => _activeTab;
        public TMP_Text BestScoreText => _bestScoreText;
        public TMP_Text AvgScoreText => _avgScoreText;
        public TMP_Text TotalGamesText => _totalGamesText;
        public TMP_Text TotalLinesText => _totalLinesText;
        public TMP_Text TotalBlocksText => _totalBlocksText;
        public TMP_Text BestComboText => _bestComboText;
        public TMP_Text ThisWeekScoreText => _thisWeekScoreText;
        public TMP_Text LastWeekScoreText => _lastWeekScoreText;
        public TMP_Text PerformanceTrendText => _performanceTrendText;
        public TMP_Text LinesPerGameText => _linesPerGameText;
        public TMP_Text LinesPerBlockText => _linesPerBlockText;
        public TMP_Text RecentInsightText => _recentInsightText;
        public TMP_Text AchievementSummaryPercentText => _achievementSummaryPercentText;
        public TMP_Text StatusText => _statusText;
        public RecentGameBarBinding[] RecentBars => _recentBars;
        public AchievementRowView AchievementRowTemplate => _achievementRowTemplate;
        public Transform AchievementRowsContainer => _achievementRowsContainer;

        protected override void Awake()
        {
            base.Awake();
            RegisterListeners();
        }

        private void OnDestroy()
        {
            if (_isOpened)
            {
                _isOpened = false;
                Closed?.Invoke();
            }

            UnregisterListeners();
            BackRequested = null;
            Opened = null;
            Closed = null;
        }

        public override void Show(float duration = 0.25f)
        {
            SelectTab(GameCenterTab.Stats, resetScroll: true);
            base.Show(duration);
            if (!_isOpened)
            {
                _isOpened = true;
                Opened?.Invoke();
            }
        }

        public override void Hide(float duration = 0.25f)
        {
            if (_isOpened)
            {
                _isOpened = false;
                Closed?.Invoke();
            }
            base.Hide(duration);
        }

        public override void SetImmediate(bool isVisible)
        {
            base.SetImmediate(isVisible);
            if (isVisible && !_isOpened)
            {
                _isOpened = true;
                Opened?.Invoke();
            }
            else if (!isVisible && _isOpened)
            {
                _isOpened = false;
                Closed?.Invoke();
            }
        }

        public void SelectTab(GameCenterTab tab, bool resetScroll = true)
        {
            _activeTab = tab;
            bool isStats = tab == GameCenterTab.Stats;

            if (_statsTabContent != null) _statsTabContent.SetActive(isStats);
            if (_achievementsTabContent != null) _achievementsTabContent.SetActive(!isStats);

            UpdateTabVisual(_statsTabButton, _statsTabBackground, _statsTabLabel, isStats);
            UpdateTabVisual(_achievementsTabButton, _achievementsTabBackground, _achievementsTabLabel, !isStats);
            UpdateAchievementsCountBadgeVisual(!isStats);

            if (resetScroll)
            {
                ResetScrollPositions();
            }
        }

        public void ResetScrollPositions()
        {
            if (_statsScrollRect != null) _statsScrollRect.verticalNormalizedPosition = 1f;
            if (_achievementsScrollRect != null) _achievementsScrollRect.verticalNormalizedPosition = 1f;
        }

        public void RequestBack()
        {
            HandleBackClicked();
        }

        public void SetReferences(Button backButton)
        {
            UnregisterListeners();
            _backButton = backButton;
            RegisterListeners();
        }

        public void SetInteractable(bool interactable)
        {
            var cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.interactable = interactable;
                cg.blocksRaycasts = interactable;
            }
            if (_backButton != null) _backButton.interactable = interactable;
        }

        private void RegisterListeners()
        {
            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
                _backButton.onClick.AddListener(HandleBackClicked);
            }

            if (_dimmerButton != null)
            {
                _dimmerButton.onClick.RemoveListener(HandleBackClicked);
                _dimmerButton.onClick.AddListener(HandleBackClicked);
            }

            if (_statsTabButton != null)
            {
                _statsTabButton.onClick.RemoveListener(HandleStatsTabClicked);
                _statsTabButton.onClick.AddListener(HandleStatsTabClicked);
            }

            if (_achievementsTabButton != null)
            {
                _achievementsTabButton.onClick.RemoveListener(HandleAchievementsTabClicked);
                _achievementsTabButton.onClick.AddListener(HandleAchievementsTabClicked);
            }
        }

        private void UnregisterListeners()
        {
            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (_dimmerButton != null)
            {
                _dimmerButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (_statsTabButton != null)
            {
                _statsTabButton.onClick.RemoveListener(HandleStatsTabClicked);
            }

            if (_achievementsTabButton != null)
            {
                _achievementsTabButton.onClick.RemoveListener(HandleAchievementsTabClicked);
            }
        }

        private void HandleStatsTabClicked()
        {
            SelectTab(GameCenterTab.Stats, resetScroll: false);
        }

        private void HandleAchievementsTabClicked()
        {
            SelectTab(GameCenterTab.Achievements, resetScroll: false);
        }

        private void HandleBackClicked()
        {
            BackRequested?.Invoke();
        }
    }
}
