using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby.GameCenter
{
    /// <summary>
    /// Passive reusable row view for an achievement item.
    /// Binds presentation DTO without accessing domain or network services.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AchievementRowView : MonoBehaviour
    {
        private static readonly Color UnlockedIconBadgeColor = new Color(0.886f, 0.969f, 0.863f, 1f);
        private static readonly Color LockedIconBadgeColor = new Color(0.988f, 0.925f, 0.816f, 1f);
        private static readonly Color UnlockedProgressTextColor = new Color(0.145f, 0.525f, 0.169f, 1f);
        private static readonly Color LockedProgressTextColor = new Color(0.353f, 0.227f, 0.169f, 1f);

        [Header("Content")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _descriptionText;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private RectTransform _fillBar;
        [SerializeField] private GameObject _completedBadge;
        [SerializeField] private Image _iconImage;

        [Header("Soft-Stationery State Visuals")]
        [SerializeField] private Image _cardBackgroundImage;
        [SerializeField] private Image _iconBadgeBackgroundImage;
        [SerializeField] private Image _progressFillImage;
        [SerializeField] private Sprite _unlockedCardSprite;
        [SerializeField] private Sprite _lockedCardSprite;
        [SerializeField] private Sprite _unlockedProgressSprite;
        [SerializeField] private Sprite _lockedProgressSprite;

        public TMP_Text TitleText => _titleText;
        public TMP_Text DescriptionText => _descriptionText;
        public TMP_Text ProgressText => _progressText;
        public RectTransform FillBar => _fillBar;
        public GameObject CompletedBadge => _completedBadge;
        public Image IconImage => _iconImage;

        public void SetReferences(
            TMP_Text titleText,
            TMP_Text progressText,
            RectTransform fillBar,
            GameObject completedBadge = null,
            TMP_Text descriptionText = null,
            Image iconImage = null)
        {
            _titleText = titleText;
            _progressText = progressText;
            _fillBar = fillBar;
            _completedBadge = completedBadge;
            _descriptionText = descriptionText;
            _iconImage = iconImage;
        }

        public void Bind(AchievementRowViewData data)
        {
            Bind(data, null);
        }

        public void Bind(AchievementRowViewData data, Sprite iconSprite)
        {
            if (_titleText != null)
            {
                _titleText.text = data.Title;
            }

            if (_descriptionText != null)
            {
                _descriptionText.text = data.Description;
            }

            if (_progressText != null)
            {
                _progressText.text = data.ProgressText;
                _progressText.color = data.IsUnlocked ? UnlockedProgressTextColor : LockedProgressTextColor;
            }

            if (_fillBar != null)
            {
                float fill = Mathf.Clamp01(data.NormalizedFill);
                _fillBar.gameObject.SetActive(fill > 0f);
                var minAnchor = _fillBar.anchorMin;
                minAnchor.x = 0f;
                _fillBar.anchorMin = minAnchor;
                var maxAnchor = _fillBar.anchorMax;
                maxAnchor.x = fill;
                _fillBar.anchorMax = maxAnchor;
                _fillBar.offsetMin = new Vector2(0f, _fillBar.offsetMin.y);
                _fillBar.offsetMax = new Vector2(0f, _fillBar.offsetMax.y);

                if (_progressFillImage == null)
                {
                    _progressFillImage = _fillBar.GetComponent<Image>();
                }
            }

            if (_progressFillImage != null)
            {
                Sprite targetProgressSprite = data.IsUnlocked ? _unlockedProgressSprite : _lockedProgressSprite;
                if (targetProgressSprite != null)
                {
                    _progressFillImage.sprite = targetProgressSprite;
                    _progressFillImage.color = Color.white;
                }
            }

            if (_cardBackgroundImage != null)
            {
                Sprite targetCardSprite = data.IsUnlocked ? _unlockedCardSprite : _lockedCardSprite;
                if (targetCardSprite != null)
                {
                    _cardBackgroundImage.sprite = targetCardSprite;
                }
            }

            if (_iconBadgeBackgroundImage != null)
            {
                _iconBadgeBackgroundImage.color = data.IsUnlocked ? UnlockedIconBadgeColor : LockedIconBadgeColor;
            }

            if (_completedBadge != null)
            {
                _completedBadge.SetActive(data.IsUnlocked);
            }

            if (_iconImage != null)
            {
                bool hasIcon = iconSprite != null;
                _iconImage.enabled = hasIcon;
                if (hasIcon)
                {
                    _iconImage.sprite = iconSprite;
                }
            }
        }
    }
}
