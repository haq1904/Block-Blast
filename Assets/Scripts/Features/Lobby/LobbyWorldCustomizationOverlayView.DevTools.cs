#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby
{
    public sealed partial class LobbyWorldCustomizationOverlayView
    {
        private static readonly Color DevUnlockOffBackgroundColor = new Color(0.75f, 0.75f, 0.75f, 0.95f);
        private static readonly Color DevUnlockOnBackgroundColor = new Color(0.24f, 0.68f, 0.34f, 0.98f);
        private static readonly Color DevUnlockOffTextColor = new Color(0.18f, 0.18f, 0.18f, 1f);
        private static readonly Color DevUnlockOnTextColor = Color.white;

        private Button _devUnlockButton;
        private Image _devUnlockBackground;
        private TextMeshProUGUI _devUnlockLabel;
        private bool _devUnlockEnabled;

        public event Action DevUnlockToggleRequested;

        public Button DevUnlockButton => _devUnlockButton;

        public void SetDevUnlockState(bool enabled)
        {
            bool changed = _devUnlockEnabled != enabled;
            _devUnlockEnabled = enabled;
            EnsureDevUnlockButton();
            UpdateDevUnlockVisuals();
            if (changed && _lastData != null)
            {
                Render(_lastData);
            }
        }

        private void EnsureDevUnlockButton()
        {
            if (_devUnlockButton != null)
            {
                return;
            }

            Transform cardTransform = ResolveDevCardTransform();

            var buttonGo = new GameObject("DevUnlockButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.layer = gameObject.layer;

            var rt = buttonGo.GetComponent<RectTransform>();
            rt.SetParent(cardTransform, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(145f, -82f);
            rt.sizeDelta = new Vector2(220f, 60f);

            _devUnlockBackground = buttonGo.GetComponent<Image>();
            _devUnlockBackground.raycastTarget = true;

            _devUnlockButton = buttonGo.GetComponent<Button>();
            _devUnlockButton.targetGraphic = _devUnlockBackground;
            _devUnlockButton.onClick.AddListener(HandleDevUnlockClicked);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.layer = gameObject.layer;
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.SetParent(rt, false);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(8f, 4f);
            labelRt.offsetMax = new Vector2(-8f, -4f);

            _devUnlockLabel = labelGo.GetComponent<TextMeshProUGUI>();
            if (_titleText != null && _titleText.font != null)
            {
                _devUnlockLabel.font = _titleText.font;
            }
            _devUnlockLabel.alignment = TextAlignmentOptions.Center;
            _devUnlockLabel.enableAutoSizing = true;
            _devUnlockLabel.fontSizeMin = 14f;
            _devUnlockLabel.fontSizeMax = 24f;
            _devUnlockLabel.fontStyle = FontStyles.Bold;
            _devUnlockLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _devUnlockLabel.overflowMode = TextOverflowModes.Ellipsis;
            _devUnlockLabel.raycastTarget = false;

            UpdateDevUnlockVisuals();
        }

        private Transform ResolveDevCardTransform()
        {
            if (_closeButton != null && _closeButton.transform.parent != null)
            {
                return _closeButton.transform.parent;
            }

            if (_titleText != null)
            {
                Transform current = _titleText.transform.parent;
                while (current != null && current != transform)
                {
                    if (current.name.IndexOf("Card", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return current;
                    }

                    current = current.parent;
                }

                if (_titleText.transform.parent != null)
                {
                    return _titleText.transform.parent;
                }
            }

            return transform;
        }

        private bool ShouldKeepRequirementsVisibleInDevMode(
            BlockBlast.Features.Lobby.WorldCustomization.WorldCustomizationCarouselItemViewData item)
        {
            if (!_devUnlockEnabled || item == null || item.Requirements == null)
            {
                return false;
            }

            for (int i = 0; i < item.Requirements.Count; i++)
            {
                if (item.Requirements[i] != null && !item.Requirements[i].IsCompleted)
                {
                    return true;
                }
            }

            return false;
        }

        private void UnregisterDevUnlockButton()
        {
            if (_devUnlockButton != null)
            {
                _devUnlockButton.onClick.RemoveListener(HandleDevUnlockClicked);
            }
        }

        private void HandleDevUnlockClicked()
        {
            if (_isCommandLocked || _isConfirmationOpen)
            {
                return;
            }

            DevUnlockToggleRequested?.Invoke();
        }

        private void UpdateDevUnlockVisuals()
        {
            if (_devUnlockBackground != null)
            {
                _devUnlockBackground.color = _devUnlockEnabled
                    ? DevUnlockOnBackgroundColor
                    : DevUnlockOffBackgroundColor;
            }

            if (_devUnlockLabel != null)
            {
                _devUnlockLabel.text = _devUnlockEnabled ? "DEV: UNLOCK ON" : "DEV: UNLOCK OFF";
                _devUnlockLabel.color = _devUnlockEnabled ? DevUnlockOnTextColor : DevUnlockOffTextColor;
            }
        }
    }
}
#endif
