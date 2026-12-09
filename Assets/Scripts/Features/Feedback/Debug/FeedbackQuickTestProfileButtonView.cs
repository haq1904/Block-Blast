using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Feedback.DebugTools
{
    /// <summary>
    /// Passive list item view representing one FeedbackProfileSO selection button.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackQuickTestProfileButtonView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _backgroundImage;
        [SerializeField] private TMP_Text _labelText;

        [Header("Selection Tint")]
        [SerializeField] private Color _normalColor = new Color(0.95f, 0.93f, 0.89f, 1f);
        [SerializeField] private Color _selectedColor = new Color(0.98f, 0.82f, 0.34f, 1f);

        private int _index;

        public event Action<int> Clicked;

        public Button Button => _button;
        public Image BackgroundImage => _backgroundImage;
        public TMP_Text LabelText => _labelText;

        private void Awake()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }
            if (_backgroundImage == null)
            {
                _backgroundImage = GetComponent<Image>();
            }
            if (_labelText == null)
            {
                _labelText = GetComponentInChildren<TMP_Text>(true);
            }
            if (_labelText != null && _labelText.raycastTarget)
            {
                _labelText.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClicked);
            }
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }
        }

        public void Bind(int index, string displayName, bool isSelected)
        {
            _index = index;
            if (_labelText != null)
            {
                _labelText.text = displayName;
            }
            SetSelected(isSelected);
        }

        public void SetSelected(bool isSelected)
        {
            if (_backgroundImage != null)
            {
                _backgroundImage.color = isSelected ? _selectedColor : _normalColor;
            }
        }

        public void ConfigureForTest(Button button, Image backgroundImage, TMP_Text labelText)
        {
            _button = button;
            _backgroundImage = backgroundImage;
            _labelText = labelText;
        }

        private void HandleClicked()
        {
            Clicked?.Invoke(_index);
        }
    }
}
