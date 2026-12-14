using System;
using BlockBlast.Core.Persistence;
using UnityEngine;

namespace BlockBlast.Features.BlockSystem
{
    /// <summary>
    /// Pure C# domain service managing player-configurable shape drag sensitivity
    /// with 0.05x quantization, safe clamping, and IKeyValueStore persistence.
    /// </summary>
    public sealed class DragSettingsService : IDragSettingsService
    {
        public const string DragSensitivityKey = "Settings.Gameplay.DragSensitivityMilli.v1";
        public const int MilliScale = 1000;
        public const float DefaultMinSensitivity = 0.75f;
        public const float DefaultMaxSensitivity = 1.75f;
        public const float DefaultSensitivityValue = 1.0f;
        public const float DefaultStepSize = 0.05f;
        public const int LowSensitivityDragThresholdPx = 18;
        public const int DefaultDragThresholdPx = 10;
        public const int HighSensitivityDragThresholdPx = 4;
        public const float MinEffectiveLiftDuration = 0.04f;

        private readonly IKeyValueStore _store;
        private readonly float _minSensitivity;
        private readonly float _maxSensitivity;
        private readonly float _defaultSensitivity;
        private readonly float _stepSize;

        private int _currentMilli;
        private bool _isDirty;

        public float DragSensitivity => _currentMilli / (float)MilliScale;

        public float NormalizedSensitivity =>
            Mathf.Approximately(_maxSensitivity, _minSensitivity)
                ? 0f
                : Mathf.InverseLerp(_minSensitivity, _maxSensitivity, DragSensitivity);

        public float MinSensitivity => _minSensitivity;
        public float MaxSensitivity => _maxSensitivity;
        public float DefaultSensitivity => _defaultSensitivity;
        public bool IsDirty => _isDirty;

        public event Action<float> DragSensitivityChanged;

        public DragSettingsService(
            IKeyValueStore store,
            float minSensitivity = DefaultMinSensitivity,
            float maxSensitivity = DefaultMaxSensitivity,
            float defaultSensitivity = DefaultSensitivityValue,
            float stepSize = DefaultStepSize)
        {
            _store = store;
            _minSensitivity = Mathf.Max(0.1f, minSensitivity);
            _maxSensitivity = Mathf.Max(_minSensitivity + 0.05f, maxSensitivity);
            _stepSize = Mathf.Max(0.01f, stepSize);
            _defaultSensitivity = QuantizeAndClamp(defaultSensitivity);
            _currentMilli = ToMilli(_defaultSensitivity);
        }

        public void LoadAndApply()
        {
            if (_store != null && _store.HasKey(DragSensitivityKey))
            {
                int storedMilli = _store.GetInt(DragSensitivityKey, ToMilli(_defaultSensitivity));
                float sanitized = QuantizeAndClamp(storedMilli / (float)MilliScale);
                _currentMilli = ToMilli(sanitized);
            }
            else
            {
                _currentMilli = ToMilli(_defaultSensitivity);
            }

            _isDirty = false;
        }

        public void SetDragSensitivity(float sensitivity)
        {
            float quantized = QuantizeAndClamp(sensitivity);
            int nextMilli = ToMilli(quantized);
            if (nextMilli == _currentMilli)
            {
                return;
            }

            _currentMilli = nextMilli;
            if (_store != null)
            {
                _store.SetInt(DragSensitivityKey, _currentMilli);
                _isDirty = true;
            }

            DragSensitivityChanged?.Invoke(DragSensitivity);
        }

        public void SetNormalizedSensitivity(float normalized)
        {
            float mapped = Mathf.Lerp(_minSensitivity, _maxSensitivity, Mathf.Clamp01(normalized));
            SetDragSensitivity(mapped);
        }

        public void ResetToDefault()
        {
            SetDragSensitivity(_defaultSensitivity);
        }

        public void Flush()
        {
            if (!_isDirty || _store == null)
            {
                return;
            }

            _store.Save();
            _isDirty = false;
        }

        public static int ComputePixelDragThreshold(float sensitivity)
        {
            float clamped = SanitizeSensitivity(sensitivity);
            if (clamped <= DefaultSensitivityValue)
            {
                float t = Mathf.InverseLerp(DefaultMinSensitivity, DefaultSensitivityValue, clamped);
                return Mathf.RoundToInt(Mathf.Lerp(LowSensitivityDragThresholdPx, DefaultDragThresholdPx, t));
            }

            float highT = Mathf.InverseLerp(DefaultSensitivityValue, DefaultMaxSensitivity, clamped);
            return Mathf.RoundToInt(Mathf.Lerp(DefaultDragThresholdPx, HighSensitivityDragThresholdPx, highT));
        }

        public static float ComputeEffectiveLiftDuration(float baseDuration, float sensitivity)
        {
            if (baseDuration <= 0f)
            {
                return 0f;
            }

            float clamped = SanitizeSensitivity(sensitivity);
            return Mathf.Max(MinEffectiveLiftDuration, baseDuration / clamped);
        }

        private static float SanitizeSensitivity(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw))
            {
                return DefaultSensitivityValue;
            }

            return Mathf.Clamp(raw, DefaultMinSensitivity, DefaultMaxSensitivity);
        }

        private float QuantizeAndClamp(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw))
            {
                return Mathf.Clamp(DefaultSensitivityValue, _minSensitivity, _maxSensitivity);
            }

            float clamped = Mathf.Clamp(raw, _minSensitivity, _maxSensitivity);
            float steps = Mathf.Round((clamped - _minSensitivity) / _stepSize);
            float quantized = _minSensitivity + steps * _stepSize;
            return Mathf.Clamp(quantized, _minSensitivity, _maxSensitivity);
        }

        private static int ToMilli(float value)
        {
            return Mathf.RoundToInt(value * MilliScale);
        }
    }
}
