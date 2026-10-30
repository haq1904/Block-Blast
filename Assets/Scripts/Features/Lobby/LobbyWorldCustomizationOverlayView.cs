using System;
using System.Collections.Generic;
using BlockBlast.Features.Lobby.WorldCustomization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Passive presentation-only view for the World Customization overlay in Lobby.
    /// Emits UI interaction events and renders WorldCustomizationLobbyViewData.
    /// Does not call services, calculate unlock requirements, or mutate persistence.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class LobbyWorldCustomizationOverlayView : LobbyPanelView
    {
        [Header("Controls")]
        [Tooltip("Close button in the header.")]
        [SerializeField] private Button _closeButton;

        [Tooltip("Full-screen dimmer behind the dialog card.")]
        [SerializeField] private Button _dimmerButton;

        [Tooltip("Previous world button in the carousel.")]
        [SerializeField] private Button _backwardButton;

        [Tooltip("Next world button in the carousel (named FowardButton in hierarchy).")]
        [SerializeField] private Button _fowardButton;

        [Tooltip("Combined Use/UnUse CTA button.")]
        [SerializeField] private Button _useButton;

        [Header("State Visuals")]
        [Tooltip("Visual graphic displayed when the button represents 'Use'.")]
        [SerializeField] private GameObject _useVisual;

        [Tooltip("Visual graphic displayed when the button represents 'UnUse'.")]
        [SerializeField] private GameObject _unuseVisual;

        [Tooltip("World preview image.")]
        [SerializeField] private Image _previewImage;

        [Tooltip("World display name text.")]
        [SerializeField] private TextMeshProUGUI _titleText;

        [Tooltip("Dimmer overlay displayed over preview when locked.")]
        [SerializeField] private GameObject _blockDimmer;

        [Tooltip("Container panel holding requirements.")]
        [SerializeField] private GameObject _unblockRequirementPanel;

        [Header("Requirements List")]
        [Tooltip("Scroll content container for requirement rows.")]
        [SerializeField] private Transform _requirementsContainer;

        [Tooltip("Template row component cloned for requirement items.")]
        [SerializeField] private LobbyWorldRequirementRowView _requirementTemplate;

        private readonly List<LobbyWorldRequirementRowView> _spawnedRows = new();
        private WorldCustomizationLobbyViewData _lastData;
        private bool _isCommandLocked;

        public event Action Opened;
        public event Action Closed;
        public event Action CloseRequested;
        public event Action PreviousRequested;
        public event Action NextRequested;
        public event Action UseRequested;
        public event Action UnuseRequested;

        public Button CloseButton => _closeButton;
        public Button DimmerButton => _dimmerButton;
        public Button BackwardButton => _backwardButton;
        public Button FowardButton => _fowardButton;
        public Button UseButton => _useButton;

        protected override void Awake()
        {
            base.Awake();
            RegisterButtonListeners();

            if (_requirementTemplate != null)
            {
                _requirementTemplate.gameObject.SetActive(false);
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Closed?.Invoke();
        }

        private void OnDestroy()
        {
            UnregisterButtonListeners();
            Opened = null;
            Closed = null;
            CloseRequested = null;
            PreviousRequested = null;
            NextRequested = null;
            UseRequested = null;
            UnuseRequested = null;
        }

        public override void Show(float duration = 0.25f)
        {
            base.Show(duration);
            Opened?.Invoke();
        }

        public override void Hide(float duration = 0.2f)
        {
            base.Hide(duration);
            Closed?.Invoke();
        }

        public void SetCommandLock(bool locked)
        {
            _isCommandLocked = locked;
            UpdateControlInteractability();
        }

        public void Render(WorldCustomizationLobbyViewData data)
        {
            _lastData = data;
            if (data == null || data.CurrentItem == null)
            {
                ClearView();
                return;
            }

            var item = data.CurrentItem;

            if (_titleText != null)
            {
                _titleText.text = item.DisplayName;
            }

            if (_previewImage != null)
            {
                _previewImage.sprite = item.PreviewSprite;
                _previewImage.enabled = item.PreviewSprite != null;
            }

            if (_blockDimmer != null)
            {
                _blockDimmer.SetActive(item.ShowDimmer);
            }

            // Requirements panel
            bool hasRequirements = item.Requirements != null && item.Requirements.Count > 0;
            if (_unblockRequirementPanel != null)
            {
                _unblockRequirementPanel.SetActive(!item.IsUnlocked && hasRequirements);
            }

            if (hasRequirements && _requirementsContainer != null && _requirementTemplate != null)
            {
                RenderRequirementRows(item.Requirements);
            }
            else
            {
                HideAllRows();
            }

            // Use / UnUse CTA state
            if (_useButton != null)
            {
                bool showUseCTA = item.CanSelect || item.CanUnselect;
                _useButton.gameObject.SetActive(showUseCTA);
                _useButton.interactable = showUseCTA && !_isCommandLocked && !data.IsBusy;

                if (_useVisual != null)
                {
                    _useVisual.SetActive(item.CanSelect);
                }

                if (_unuseVisual != null)
                {
                    _unuseVisual.SetActive(item.CanUnselect);
                }
            }

            UpdateControlInteractability();
        }

        private void RenderRequirementRows(IReadOnlyList<WorldCustomizationRequirementRowViewData> reqs)
        {
            while (_spawnedRows.Count < reqs.Count)
            {
                var instance = Instantiate(_requirementTemplate, _requirementsContainer);
                _spawnedRows.Add(instance);
            }

            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (i < reqs.Count)
                {
                    _spawnedRows[i].Render(reqs[i]);
                }
                else
                {
                    _spawnedRows[i].gameObject.SetActive(false);
                }
            }
        }

        private void HideAllRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null)
                {
                    _spawnedRows[i].gameObject.SetActive(false);
                }
            }
        }

        private void ClearView()
        {
            if (_titleText != null) _titleText.text = string.Empty;
            if (_previewImage != null) _previewImage.enabled = false;
            if (_blockDimmer != null) _blockDimmer.SetActive(false);
            if (_unblockRequirementPanel != null) _unblockRequirementPanel.SetActive(false);
            if (_useButton != null) _useButton.gameObject.SetActive(false);
            HideAllRows();
            UpdateControlInteractability();
        }

        private void UpdateControlInteractability()
        {
            bool canNavigate = _lastData != null && _lastData.CanNavigate && !_isCommandLocked;
            bool canClose = (_lastData == null || _lastData.CanClose) && !_isCommandLocked;

            if (_backwardButton != null)
            {
                _backwardButton.interactable = canNavigate && _lastData != null && _lastData.HasPrevious;
            }

            if (_fowardButton != null)
            {
                _fowardButton.interactable = canNavigate && _lastData != null && _lastData.HasNext;
            }

            if (_closeButton != null)
            {
                _closeButton.interactable = canClose;
            }

            if (_dimmerButton != null)
            {
                _dimmerButton.interactable = canClose;
            }
        }

        private void RegisterButtonListeners()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
            if (_dimmerButton != null) _dimmerButton.onClick.AddListener(HandleCloseClicked);
            if (_backwardButton != null) _backwardButton.onClick.AddListener(HandleBackwardClicked);
            if (_fowardButton != null) _fowardButton.onClick.AddListener(HandleForwardClicked);
            if (_useButton != null) _useButton.onClick.AddListener(HandleUseClicked);
        }

        private void UnregisterButtonListeners()
        {
            if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
            if (_dimmerButton != null) _dimmerButton.onClick.RemoveListener(HandleCloseClicked);
            if (_backwardButton != null) _backwardButton.onClick.RemoveListener(HandleBackwardClicked);
            if (_fowardButton != null) _fowardButton.onClick.RemoveListener(HandleForwardClicked);
            if (_useButton != null) _useButton.onClick.RemoveListener(HandleUseClicked);
        }

        private void HandleCloseClicked()
        {
            if (_isCommandLocked) return;
            if (_lastData != null && !_lastData.CanClose) return;
            CloseRequested?.Invoke();
        }

        private void HandleBackwardClicked()
        {
            if (_isCommandLocked) return;
            if (_lastData == null || !_lastData.CanNavigate) return;
            PreviousRequested?.Invoke();
        }

        private void HandleForwardClicked()
        {
            if (_isCommandLocked) return;
            if (_lastData == null || !_lastData.CanNavigate) return;
            NextRequested?.Invoke();
        }

        private void HandleUseClicked()
        {
            if (_isCommandLocked || _lastData == null || _lastData.CurrentItem == null) return;

            if (_lastData.CurrentItem.CanSelect)
            {
                UseRequested?.Invoke();
            }
            else if (_lastData.CurrentItem.CanUnselect)
            {
                UnuseRequested?.Invoke();
            }
        }

        public void RequestClose() => HandleCloseClicked();

        public void SetDimmerButton(Button dimmerButton)
        {
            if (_dimmerButton != null) _dimmerButton.onClick.RemoveListener(HandleCloseClicked);
            _dimmerButton = dimmerButton;
            if (_dimmerButton != null) _dimmerButton.onClick.AddListener(HandleCloseClicked);
        }

        public void SetReferences(Button closeButton, Button ctaButton, Button dimmerButton)
        {
            UnregisterButtonListeners();
            _closeButton = closeButton;
            _useButton = ctaButton;
            _dimmerButton = dimmerButton;
            RegisterButtonListeners();
        }

        public void SetReferences(
            Button closeButton,
            Button dimmerButton,
            Button backwardButton,
            Button fowardButton,
            Button useButton,
            GameObject useVisual,
            GameObject unuseVisual,
            Image previewImage,
            TextMeshProUGUI titleText,
            GameObject blockDimmer,
            GameObject unblockRequirementPanel,
            Transform requirementsContainer,
            LobbyWorldRequirementRowView requirementTemplate)
        {
            UnregisterButtonListeners();
            _closeButton = closeButton;
            _dimmerButton = dimmerButton;
            _backwardButton = backwardButton;
            _fowardButton = fowardButton;
            _useButton = useButton;
            _useVisual = useVisual;
            _unuseVisual = unuseVisual;
            _previewImage = previewImage;
            _titleText = titleText;
            _blockDimmer = blockDimmer;
            _unblockRequirementPanel = unblockRequirementPanel;
            _requirementsContainer = requirementsContainer;
            _requirementTemplate = requirementTemplate;
            RegisterButtonListeners();
        }
    }
}
