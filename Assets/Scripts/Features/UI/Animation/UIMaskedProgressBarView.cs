using System.Globalization;
using TMPro;
using UnityEngine;

namespace BlockBlast.Features.UI.Animation
{
    /// <summary>
    /// Slides the FillArea horizontally within a masked Viewport based on progress.
    /// Preserves rounded fill caps without modifying width or using Image.fillAmount.
    /// Expected contract: FillArea is a direct child of Viewport, with FillArea.pivot.x = 1.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIMaskedProgressBarView : MonoBehaviour
    {
        [SerializeField] private RectTransform _viewport;
        [SerializeField] private RectTransform _fillArea;
        [SerializeField] private TextMeshProUGUI _valueText;
        [SerializeField, Range(0f, 1f)] private float _normalizedProgress;

        public float NormalizedProgress => _normalizedProgress;

        public void SetProgress(float normalizedValue)
        {
            _normalizedProgress = Mathf.Clamp01(normalizedValue);
            SetValueText($"{Mathf.RoundToInt(_normalizedProgress * 100f)}%");
            ApplyProgress();
        }

        public void SetProgress(float currentValue, float targetValue)
        {
            _normalizedProgress = targetValue > 0f
                ? Mathf.Clamp01(currentValue / targetValue)
                : 0f;

            SetValueText($"{FormatValue(currentValue)} / {FormatValue(targetValue)}");
            ApplyProgress();
        }

        public void Refresh()
        {
            ApplyProgress();
        }

        private void OnEnable()
        {
            ApplyProgress();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyProgress();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplyProgress();
        }
#endif

        private void ApplyProgress()
        {
            if (_viewport == null || _fillArea == null)
            {
                return;
            }

            Rect viewportRect = _viewport.rect;
            float targetX = viewportRect.xMin + viewportRect.width * _normalizedProgress;

            Vector3 localPos = _fillArea.localPosition;
            localPos.x = targetX;
            _fillArea.localPosition = localPos;
        }

        private void SetValueText(string value)
        {
            if (_valueText != null)
            {
                _valueText.text = value;
            }
        }

        private static string FormatValue(float value)
        {
            return Mathf.Approximately(value, Mathf.Round(value))
                ? Mathf.RoundToInt(value).ToString("N0", CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
