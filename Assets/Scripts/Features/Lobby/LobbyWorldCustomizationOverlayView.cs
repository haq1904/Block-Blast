using System;
using System.Collections.Generic;
using BlockBlast.Features.Lobby.WorldCustomization;
using DG.Tweening;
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

        [Header("Confirmation Modal")]
        [Tooltip("Root GameObject of the world switch confirmation modal.")]
        [SerializeField] private GameObject _confirmationModalRoot;

        [Tooltip("CanvasGroup driving fade transitions for the confirmation modal.")]
        [SerializeField] private CanvasGroup _confirmationCanvasGroup;

        [Tooltip("RectTransform of the confirmation card for scale transitions.")]
        [SerializeField] private RectTransform _confirmationCardRect;

        [Tooltip("Full-screen dimmer button behind the confirmation card.")]
        [SerializeField] private Button _confirmationDimmerButton;

        [Tooltip("Confirmation prompt message text.")]
        [SerializeField] private TextMeshProUGUI _confirmationMessageText;

        [Tooltip("Primary confirm button that commits the world switch.")]
        [SerializeField] private Button _confirmAcceptButton;

        [Tooltip("Secondary cancel button that dismisses the confirmation modal.")]
        [SerializeField] private Button _confirmCancelButton;

        private readonly List<LobbyWorldRequirementRowView> _spawnedRows = new();
        private WorldCustomizationLobbyViewData _lastData;
        private bool _isCommandLocked;
        private bool _isConfirmationOpen;
        private Sequence _confirmationTween;

        public event Action Opened;
        public event Action Closed;
        public event Action CloseRequested;
        public event Action PreviousRequested;
        public event Action NextRequested;
        public event Action UseRequested;
        public event Action ConfirmAccepted;
        public event Action ConfirmCancelled;

        public Button CloseButton => _closeButton;
        public Button DimmerButton => _dimmerButton;
        public Button BackwardButton => _backwardButton;
        public Button FowardButton => _fowardButton;
        public Button UseButton => _useButton;
        public Button ConfirmAcceptButton => _confirmAcceptButton;
        public Button ConfirmCancelButton => _confirmCancelButton;
        public Button ConfirmationDimmerButton => _confirmationDimmerButton;
        public bool IsConfirmationOpen => _isConfirmationOpen;

        protected override void Awake()
        {
            base.Awake();
            RegisterButtonListeners();

            if (_requirementTemplate != null)
            {
                _requirementTemplate.gameObject.SetActive(false);
            }

            HideConfirmation(immediate: true);
        }

        protected override void OnDisable()
        {
            HideConfirmation(immediate: true);
            base.OnDisable();
            Closed?.Invoke();
        }

        private void OnDestroy()
        {
            _confirmationTween?.Kill();
            _confirmationTween = null;

            UnregisterButtonListeners();
            Opened = null;
            Closed = null;
            CloseRequested = null;
            PreviousRequested = null;
            NextRequested = null;
            UseRequested = null;
            ConfirmAccepted = null;
            ConfirmCancelled = null;
        }

        public override void Show(float duration = 0.25f)
        {
            HideConfirmation(immediate: true);
            base.Show(duration);
            Opened?.Invoke();
        }

        public override void Hide(float duration = 0.2f)
        {
            HideConfirmation(immediate: true);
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

            // Selected world displays checked badge and remains non-interactable; unlocked unselected world is selectable
            if (_useButton != null)
            {
                bool showUseBadge = item.IsUnlocked || item.IsSelected;
                _useButton.gameObject.SetActive(showUseBadge);
                _useButton.interactable = item.CanSelect && !_isCommandLocked && !_isConfirmationOpen && !data.IsBusy;

                if (_useVisual != null)
                {
                    _useVisual.SetActive(item.IsSelected);
                }

                if (_unuseVisual != null)
                {
                    _unuseVisual.SetActive(!item.IsSelected);
                }
            }

            UpdateControlInteractability();
        }

        public void ShowConfirmation(string worldDisplayName)
        {
            _isConfirmationOpen = true;

            if (_confirmationMessageText != null)
            {
                string safeName = string.IsNullOrWhiteSpace(worldDisplayName) ? "this world" : worldDisplayName;
                _confirmationMessageText.text = $"Switch to {safeName}?";
            }

            if (_confirmAcceptButton != null) _confirmAcceptButton.interactable = true;
            if (_confirmCancelButton != null) _confirmCancelButton.interactable = true;
            if (_confirmationDimmerButton != null) _confirmationDimmerButton.interactable = true;

            UpdateControlInteractability();
            PlayConfirmationShowTransition();
        }

        public void HideConfirmation(bool immediate = false)
        {
            _isConfirmationOpen = false;
            _confirmationTween?.Kill();
            _confirmationTween = null;

            if (_confirmationModalRoot == null)
            {
                UpdateControlInteractability();
                return;
            }

            if (immediate || !_confirmationModalRoot.activeInHierarchy)
            {
                if (_confirmationCanvasGroup != null)
                {
                    _confirmationCanvasGroup.alpha = 0f;
                    _confirmationCanvasGroup.interactable = false;
                    _confirmationCanvasGroup.blocksRaycasts = false;
                }

                if (_confirmationCardRect != null)
                {
                    _confirmationCardRect.localScale = Vector3.one;
                }

                _confirmationModalRoot.SetActive(false);
                UpdateControlInteractability();
                return;
            }

            if (_confirmationCanvasGroup != null)
            {
                _confirmationCanvasGroup.interactable = false;
                _confirmationCanvasGroup.blocksRaycasts = false;
            }

            var seq = DOTween.Sequence();
            seq.SetTarget(_confirmationModalRoot);
            seq.SetLink(_confirmationModalRoot, LinkBehaviour.KillOnDisable);

            if (_confirmationCanvasGroup != null)
            {
                seq.Join(_confirmationCanvasGroup.DOFade(0f, 0.14f).SetEase(Ease.InQuad));
            }

            if (_confirmationCardRect != null)
            {
                seq.Join(_confirmationCardRect.DOScale(0.92f, 0.14f).SetEase(Ease.InQuad));
            }

            seq.OnComplete(() =>
            {
                if (_confirmationCardRect != null)
                {
                    _confirmationCardRect.localScale = Vector3.one;
                }

                if (_confirmationModalRoot != null)
                {
                    _confirmationModalRoot.SetActive(false);
                }
            });

            _confirmationTween = seq;
            UpdateControlInteractability();
        }

        private void PlayConfirmationShowTransition()
        {
            if (_confirmationModalRoot == null) return;

            _confirmationTween?.Kill();
            _confirmationModalRoot.SetActive(true);

            if (_confirmationCanvasGroup != null)
            {
                _confirmationCanvasGroup.alpha = 0f;
                _confirmationCanvasGroup.interactable = true;
                _confirmationCanvasGroup.blocksRaycasts = true;
            }

            if (_confirmationCardRect != null)
            {
                _confirmationCardRect.localScale = Vector3.one * 0.92f;
            }

            if (!gameObject.activeInHierarchy)
            {
                if (_confirmationCanvasGroup != null) _confirmationCanvasGroup.alpha = 1f;
                if (_confirmationCardRect != null) _confirmationCardRect.localScale = Vector3.one;
                return;
            }

            var seq = DOTween.Sequence();
            seq.SetTarget(_confirmationModalRoot);
            seq.SetLink(_confirmationModalRoot, LinkBehaviour.KillOnDisable);

            if (_confirmationCanvasGroup != null)
            {
                seq.Join(_confirmationCanvasGroup.DOFade(1f, 0.18f).SetEase(Ease.OutQuad));
            }

            if (_confirmationCardRect != null)
            {
                seq.Join(_confirmationCardRect.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
            }

            _confirmationTween = seq;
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
            bool canNavigate = _lastData != null && _lastData.CanNavigate && !_isCommandLocked && !_isConfirmationOpen;
            bool canClose = (_lastData == null || _lastData.CanClose) && !_isCommandLocked && !_isConfirmationOpen;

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

            if (_useButton != null && _lastData != null && _lastData.CurrentItem != null)
            {
                _useButton.interactable = _lastData.CurrentItem.CanSelect &&
                                          !_isCommandLocked &&
                                          !_isConfirmationOpen &&
                                          !_lastData.IsBusy;
            }
        }

        private void RegisterButtonListeners()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
            if (_dimmerButton != null) _dimmerButton.onClick.AddListener(HandleCloseClicked);
            if (_backwardButton != null) _backwardButton.onClick.AddListener(HandleBackwardClicked);
            if (_fowardButton != null) _fowardButton.onClick.AddListener(HandleForwardClicked);
            if (_useButton != null) _useButton.onClick.AddListener(HandleUseClicked);
            if (_confirmAcceptButton != null) _confirmAcceptButton.onClick.AddListener(HandleConfirmAcceptClicked);
            if (_confirmCancelButton != null) _confirmCancelButton.onClick.AddListener(HandleConfirmCancelClicked);
            if (_confirmationDimmerButton != null) _confirmationDimmerButton.onClick.AddListener(HandleConfirmCancelClicked);
        }

        private void UnregisterButtonListeners()
        {
            if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
            if (_dimmerButton != null) _dimmerButton.onClick.RemoveListener(HandleCloseClicked);
            if (_backwardButton != null) _backwardButton.onClick.RemoveListener(HandleBackwardClicked);
            if (_fowardButton != null) _fowardButton.onClick.RemoveListener(HandleForwardClicked);
            if (_useButton != null) _useButton.onClick.RemoveListener(HandleUseClicked);
            if (_confirmAcceptButton != null) _confirmAcceptButton.onClick.RemoveListener(HandleConfirmAcceptClicked);
            if (_confirmCancelButton != null) _confirmCancelButton.onClick.RemoveListener(HandleConfirmCancelClicked);
            if (_confirmationDimmerButton != null) _confirmationDimmerButton.onClick.RemoveListener(HandleConfirmCancelClicked);
        }

        private void HandleCloseClicked()
        {
            if (_isCommandLocked || _isConfirmationOpen) return;
            if (_lastData != null && !_lastData.CanClose) return;
            CloseRequested?.Invoke();
        }

        private void HandleBackwardClicked()
        {
            if (_isCommandLocked || _isConfirmationOpen) return;
            if (_lastData == null || !_lastData.CanNavigate) return;
            PreviousRequested?.Invoke();
        }

        private void HandleForwardClicked()
        {
            if (_isCommandLocked || _isConfirmationOpen) return;
            if (_lastData == null || !_lastData.CanNavigate) return;
            NextRequested?.Invoke();
        }

        private void HandleUseClicked()
        {
            if (_isCommandLocked || _isConfirmationOpen || _lastData == null || _lastData.IsBusy || _lastData.CurrentItem == null) return;
            if (!_lastData.CurrentItem.CanSelect) return;

            // Lock button synchronously on first tap to block same-frame multi-click spam
            if (_useButton != null)
            {
                _useButton.interactable = false;
            }

            UseRequested?.Invoke();
        }

        private void HandleConfirmAcceptClicked()
        {
            if (_isCommandLocked || !_isConfirmationOpen) return;

            if (_confirmAcceptButton != null) _confirmAcceptButton.interactable = false;
            if (_confirmCancelButton != null) _confirmCancelButton.interactable = false;
            if (_confirmationDimmerButton != null) _confirmationDimmerButton.interactable = false;

            HideConfirmation(immediate: false);
            ConfirmAccepted?.Invoke();
        }

        private void HandleConfirmCancelClicked()
        {
            if (_isCommandLocked || !_isConfirmationOpen) return;

            HideConfirmation(immediate: false);
            ConfirmCancelled?.Invoke();
        }

        public void SetConfirmationReferences(
            GameObject modalRoot,
            CanvasGroup canvasGroup,
            RectTransform cardRect,
            Button dimmerButton,
            TextMeshProUGUI messageText,
            Button confirmAcceptButton,
            Button confirmCancelButton)
        {
            UnregisterButtonListeners();
            _confirmationModalRoot = modalRoot;
            _confirmationCanvasGroup = canvasGroup;
            _confirmationCardRect = cardRect;
            _confirmationDimmerButton = dimmerButton;
            _confirmationMessageText = messageText;
            _confirmAcceptButton = confirmAcceptButton;
            _confirmCancelButton = confirmCancelButton;
            RegisterButtonListeners();
            HideConfirmation(immediate: true);
        }

        public void RequestClose() => HandleCloseClicked();

        public void ForceCloseImmediate()
        {
            HideConfirmation(immediate: true);
            SetImmediate(false);
            CloseRequested?.Invoke();
        }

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
