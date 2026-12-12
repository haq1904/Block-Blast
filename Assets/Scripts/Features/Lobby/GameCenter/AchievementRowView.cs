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
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _descriptionText;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private RectTransform _fillBar;
        [SerializeField] private GameObject _completedBadge;
        [SerializeField] private Image _iconImage;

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
            }

            if (_fillBar != null)
            {
                float fill = Mathf.Clamp01(data.NormalizedFill);
                _fillBar.gameObject.SetActive(fill > 0f);
                var anchor = _fillBar.anchorMax;
                anchor.x = fill;
                _fillBar.anchorMax = anchor;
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
