using BlockBlast.Features.UI.Animation;
using TMPro;
using UnityEngine;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    /// <summary>
    /// Passive presentation component for rendering a single world unlock requirement row.
    /// Updates title text, masked sliding progress bar, and completion checkbox visual.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyWorldRequirementRowView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private UIMaskedProgressBarView _progressBar;
        [SerializeField] private GameObject _completeObject;
        [SerializeField] private GameObject _uncompleteObject;

        public void SetReferences(
            TextMeshProUGUI titleText,
            UIMaskedProgressBarView progressBar,
            GameObject completeObject,
            GameObject uncompleteObject)
        {
            _titleText = titleText;
            _progressBar = progressBar;
            _completeObject = completeObject;
            _uncompleteObject = uncompleteObject;
        }

        public void Render(WorldCustomizationRequirementRowViewData data)
        {
            if (data == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            Render(data.Description, data.CurrentValue, data.TargetValue, data.IsCompleted);
        }

        public void Render(string title, float currentValue, float targetValue, bool isCompleted)
        {
            if (_titleText != null)
            {
                _titleText.text = title ?? string.Empty;
            }

            if (_progressBar != null)
            {
                _progressBar.SetProgress(currentValue, targetValue);
            }

            if (_completeObject != null)
            {
                _completeObject.SetActive(isCompleted);
            }

            if (_uncompleteObject != null)
            {
                _uncompleteObject.SetActive(!isCompleted);
            }
        }
    }
}
