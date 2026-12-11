using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby
{
    public sealed partial class LobbyWorldCustomizationOverlayView
    {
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
    }
}
