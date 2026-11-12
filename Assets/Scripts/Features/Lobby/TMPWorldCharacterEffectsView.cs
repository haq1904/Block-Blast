using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    public enum TMPWorldCharacterEffectMode
    {
        Bounce = 0,
        Breeze = 1,
        TurnShake = 2,
        Wave = 3
    }

    /// <summary>
    /// Passive View component orchestrating glyph vertex-level animations (Bounce, Breeze, TurnShake, Wave)
    /// on world-space TextMeshPro labels with zero per-frame garbage collection allocations.
    /// Supports independent toggling and additive composition of multiple effects in a single pass.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class TMPWorldCharacterEffectsView : MonoBehaviour
    {
        [Header("Target & Runtime")]
        [Tooltip("Whether to automatically play enabled effects on enable.")]
        [SerializeField] private bool _playOnEnable = true;

        [Tooltip("Whether the animation updates using unscaled time.")]
        [SerializeField] private bool _useUnscaledTime = true;

        [Tooltip("Whether enabled effects loop continuously.")]
        [SerializeField] private bool _loop = true;

        [Tooltip("Initial delay in seconds before the first effect cycle starts.")]
        [SerializeField, Min(0f)] private float _initialDelay = 0f;

        [Header("Enabled Effects")]
        [Tooltip("Enable bounce motion: characters hop vertically in sequence.")]
        [SerializeField] private bool _enableBounce = true;

        [Tooltip("Enable breeze motion: characters drift, lift, tilt and shimmer.")]
        [SerializeField] private bool _enableBreeze = false;

        [Tooltip("Enable turn motion: characters rotate sequentially around local Z.")]
        [SerializeField] private bool _enableTurnShake = false;

        [Tooltip("Enable wave motion: a sequential wave passes from the first character to the last.")]
        [SerializeField] private bool _enableWave = false;

        [Header("Bounce Settings")]
        [Tooltip("Peak vertical bounce height from local text base in local text units.")]
        [SerializeField, Min(0f)] private float _bounceHeight = 0.35f;

        [Tooltip("Duration in seconds for a character to reach the peak.")]
        [SerializeField, Min(0.01f)] private float _bounceUpDuration = 0.15f;

        [Tooltip("Duration in seconds for a character to fall back to baseline.")]
        [SerializeField, Min(0.01f)] private float _bounceDownDuration = 0.20f;

        [Tooltip("Easing curve for the upward leg of the bounce.")]
        [SerializeField] private Ease _bounceEaseUp = Ease.OutQuad;

        [Tooltip("Easing curve for the downward leg of the bounce.")]
        [SerializeField] private Ease _bounceEaseDown = Ease.InQuad;

        [Tooltip("Delay between successive characters starting their bounce.")]
        [SerializeField, Min(0.001f)] private float _bounceStaggerDelay = 0.08f;

        [Tooltip("Cooldown interval in seconds before the next bounce cycle starts.")]
        [SerializeField, Min(0f)] private float _bounceCycleInterval = 2.5f;

        [Header("Breeze Settings")]
        [Tooltip("Horizontal push along local X imparted by the gust.")]
        [SerializeField] private float _breezeDriftX = 0.08f;

        [Tooltip("Vertical lift along local Y imparted by the gust.")]
        [SerializeField] private float _breezeLiftY = 0.05f;

        [Tooltip("Roll angle in degrees around local Z imparted by the gust.")]
        [SerializeField] private float _breezeTiltZ = 4.0f;

        [Tooltip("Duration in seconds each character feels the gust.")]
        [SerializeField, Min(0.01f)] private float _breezeCharacterDuration = 0.60f;

        [Tooltip("Delay between successive characters catching the breeze.")]
        [SerializeField, Min(0.001f)] private float _breezeStaggerDelay = 0.06f;

        [Tooltip("Cooldown interval in seconds between breeze gusts.")]
        [SerializeField, Min(0f)] private float _breezeInterval = 4.0f;

        [Tooltip("Easing curve shaping the breeze pulse.")]
        [SerializeField] private Ease _breezeEase = Ease.InOutSine;

        [Tooltip("Whether to tint characters with a shimmer color while catching the breeze.")]
        [SerializeField] private bool _breezeShimmerEnabled = true;

        [Tooltip("Shimmer tint color.")]
        [SerializeField] private Color _breezeShimmerColor = new Color(1.30f, 1.25f, 0.90f, 1.0f);

        [Tooltip("Maximum shimmer blend strength (0 to 1).")]
        [SerializeField, Range(0f, 1f)] private float _breezeShimmerStrength = 0.8f;

        [Header("Turn Shake Settings")]

        [Tooltip("Maximum roll rotation in degrees around local Z.")]
        [SerializeField] private float _turnShakeRotationZ = 3.5f;

        [Tooltip("Duration in seconds for a character to rotate toward its peak angle.")]
        [SerializeField, Min(0.01f)] private float _turnShakeDuration = 0.16f;

        [Tooltip("Duration in seconds for the elastic return to the original Z rotation.")]
        [SerializeField, Min(0.01f)] private float _turnShakeReturnDuration = 0.24f;

        [Tooltip("Easing curve for the gentle rotation toward the peak angle.")]
        [SerializeField] private Ease _turnShakeEase = Ease.OutSine;

        [Tooltip("Delay between successive characters starting their shake.")]
        [SerializeField, Min(0.001f)] private float _turnShakeStaggerDelay = 0.10f;

        [Tooltip("Cooldown interval in seconds between shake cycles.")]
        [SerializeField, Min(0f)] private float _turnShakeInterval = 3.0f;

        [Tooltip("Elastic easing curve for the return to the original Z rotation.")]
        [SerializeField] private Ease _turnShakeReturnEase = Ease.OutBack;

        [Header("Wave Settings")]
        [Tooltip("Horizontal amplitude along local X.")]
        [SerializeField] private float _waveAmplitudeX = 0f;

        [Tooltip("Vertical amplitude along local Y.")]
        [SerializeField] private float _waveAmplitudeY = 0.06f;

        [Tooltip("Roll tilt amplitude around local Z in degrees.")]
        [SerializeField] private float _waveTiltZ = 2.5f;

        [Tooltip("Duration in seconds for one character to complete its wave motion.")]
        [SerializeField, Min(0.1f)] private float _wavePeriod = 2.0f;

        [Tooltip("Delay between successive characters joining the wave.")]
        [SerializeField, Min(0.001f)] private float _waveStaggerDelay = 0.10f;

        [Tooltip("Cooldown interval in seconds after the wave reaches the last character.")]
        [SerializeField, Min(0f)] private float _waveInterval = 2.5f;

        [Tooltip("Easing curve that shapes the wave motion.")]
        [SerializeField] private Ease _waveEase = Ease.Linear;

        private TMP_Text _text;
        private Sequence _driverSequence;
        private float _driverTime;
        private Vector3[][] _cachedBaselineVertices;
        private Color32[][] _cachedBaselineColors;
        private bool _isRefreshingTextMesh;
        private bool _isPlaying;

        public bool IsPlaying => _isPlaying;

        public bool HasAnyEffectEnabled => _enableBounce || _enableBreeze || _enableTurnShake || _enableWave;

        public bool EnableBounce
        {
            get => _enableBounce;
            set => SetEffectEnabled(TMPWorldCharacterEffectMode.Bounce, value);
        }

        public bool EnableBreeze
        {
            get => _enableBreeze;
            set => SetEffectEnabled(TMPWorldCharacterEffectMode.Breeze, value);
        }

        public bool EnableTurnShake
        {
            get => _enableTurnShake;
            set => SetEffectEnabled(TMPWorldCharacterEffectMode.TurnShake, value);
        }

        public bool EnableWave
        {
            get => _enableWave;
            set => SetEffectEnabled(TMPWorldCharacterEffectMode.Wave, value);
        }

        private void Awake()
        {
            EnsureTextComponent();
        }

        private void OnEnable()
        {
            EnsureTextComponent();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(HandleTextChanged);

            if (_playOnEnable && HasAnyEffectEnabled)
            {
                Play();
            }
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
            Stop(resetVertices: true);
        }

        private void OnDestroy()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
            Stop(resetVertices: false);
        }

        private void OnValidate()
        {
            _initialDelay = Mathf.Max(0f, _initialDelay);
            _bounceHeight = Mathf.Max(0f, _bounceHeight);
            _bounceUpDuration = Mathf.Max(0.01f, _bounceUpDuration);
            _bounceDownDuration = Mathf.Max(0.01f, _bounceDownDuration);
            _bounceStaggerDelay = Mathf.Max(0.001f, _bounceStaggerDelay);
            _bounceCycleInterval = Mathf.Max(0f, _bounceCycleInterval);

            _breezeCharacterDuration = Mathf.Max(0.01f, _breezeCharacterDuration);
            _breezeStaggerDelay = Mathf.Max(0.001f, _breezeStaggerDelay);
            _breezeInterval = Mathf.Max(0f, _breezeInterval);
            _breezeShimmerStrength = Mathf.Clamp01(_breezeShimmerStrength);

            _turnShakeDuration = Mathf.Max(0.01f, _turnShakeDuration);
            _turnShakeReturnDuration = Mathf.Max(0.01f, _turnShakeReturnDuration);
            _turnShakeStaggerDelay = Mathf.Max(0.001f, _turnShakeStaggerDelay);
            _turnShakeInterval = Mathf.Max(0f, _turnShakeInterval);

            _wavePeriod = Mathf.Max(0.1f, _wavePeriod);
            _waveStaggerDelay = Mathf.Max(0.001f, _waveStaggerDelay);
            _waveInterval = Mathf.Max(0f, _waveInterval);

            if (!Application.isPlaying || !isActiveAndEnabled) return;
            if (HasAnyEffectEnabled)
            {
                if (!_isPlaying) Play();
            }
            else if (_isPlaying)
            {
                Stop(resetVertices: true);
            }
        }

        private void EnsureTextComponent()
        {
            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }
        }

        private void HandleTextChanged(UnityEngine.Object changedObject)
        {
            if (changedObject != _text || !isActiveAndEnabled || _isRefreshingTextMesh) return;

            // TMP raises this event after it has regenerated the mesh. Re-entering
            // ForceMeshUpdate or Play here would recursively trigger this callback.
            CacheBaseline(_text.textInfo);
        }

        public void SetEffectEnabled(TMPWorldCharacterEffectMode effect, bool enabled, bool restart = true)
        {
            switch (effect)
            {
                case TMPWorldCharacterEffectMode.Bounce:
                    _enableBounce = enabled;
                    break;
                case TMPWorldCharacterEffectMode.Breeze:
                    _enableBreeze = enabled;
                    break;
                case TMPWorldCharacterEffectMode.TurnShake:
                    _enableTurnShake = enabled;
                    break;
                case TMPWorldCharacterEffectMode.Wave:
                    _enableWave = enabled;
                    break;
            }

            if (!HasAnyEffectEnabled)
            {
                Stop(resetVertices: true);
                return;
            }

            if (restart && isActiveAndEnabled && Application.isPlaying)
            {
                Restart();
            }
        }

        public void Restart()
        {
            Stop(resetVertices: true);
            Play();
        }

        public void Play()
        {
            Stop(resetVertices: true);
            EnsureTextComponent();
            if (_text == null || !HasAnyEffectEnabled) return;

            RefreshTextMeshAndCacheBaseline();
            TMP_TextInfo textInfo = _text.textInfo;
            if (textInfo == null || textInfo.characterCount == 0) return;

            int visibleCount = 0;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                if (textInfo.characterInfo[i].isVisible) visibleCount++;
            }

            if (visibleCount == 0) return;

            _driverTime = 0f;
            _driverSequence = DOTween.Sequence();
            _driverSequence.SetTarget(this);
            _driverSequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);
            _driverSequence.SetUpdate(_useUnscaledTime);

            if (_initialDelay > 0f)
            {
                _driverSequence.AppendInterval(_initialDelay);
            }

            if (_loop)
            {
                const float durationBlock = 3600f;
                _driverSequence.Append(
                    DOTween.To(() => _driverTime, val => _driverTime = val, durationBlock, durationBlock)
                           .SetEase(Ease.Linear));
                _driverSequence.SetLoops(-1, LoopType.Incremental);
            }
            else
            {
                float totalDuration = CalculateMaxActiveDuration(visibleCount);
                if (totalDuration <= 0.001f) totalDuration = 1f;

                _driverSequence.Append(
                    DOTween.To(() => _driverTime, val => _driverTime = val, totalDuration, totalDuration)
                           .SetEase(Ease.Linear));
                _driverSequence.OnComplete(() => Stop(resetVertices: true));
            }

            _isPlaying = true;
        }

        private void RefreshTextMeshAndCacheBaseline()
        {
            if (_text == null) return;

            _isRefreshingTextMesh = true;
            try
            {
                _text.ForceMeshUpdate();
                CacheBaseline(_text.textInfo);
            }
            finally
            {
                _isRefreshingTextMesh = false;
            }
        }

        public void Stop(bool resetVertices = true)
        {
            if (_driverSequence != null)
            {
                _driverSequence.Kill();
                _driverSequence = null;
            }

            _isPlaying = false;
            _driverTime = 0f;

            if (resetVertices)
            {
                RestoreBaseline();
            }
        }

        private void CacheBaseline(TMP_TextInfo textInfo)
        {
            if (textInfo == null || textInfo.meshInfo == null) return;
            int meshCount = textInfo.meshInfo.Length;
            if (_cachedBaselineVertices == null || _cachedBaselineVertices.Length != meshCount)
            {
                _cachedBaselineVertices = new Vector3[meshCount][];
                _cachedBaselineColors = new Color32[meshCount][];
            }

            for (int m = 0; m < meshCount; m++)
            {
                Vector3[] srcVerts = textInfo.meshInfo[m].vertices;
                Color32[] srcColors = textInfo.meshInfo[m].colors32;
                if (srcVerts == null) continue;

                if (_cachedBaselineVertices[m] == null || _cachedBaselineVertices[m].Length != srcVerts.Length)
                {
                    _cachedBaselineVertices[m] = new Vector3[srcVerts.Length];
                }
                Array.Copy(srcVerts, _cachedBaselineVertices[m], srcVerts.Length);

                if (srcColors != null)
                {
                    if (_cachedBaselineColors[m] == null || _cachedBaselineColors[m].Length != srcColors.Length)
                    {
                        _cachedBaselineColors[m] = new Color32[srcColors.Length];
                    }
                    Array.Copy(srcColors, _cachedBaselineColors[m], srcColors.Length);
                }
            }
        }

        private void RestoreBaseline()
        {
            if (_text == null || _cachedBaselineVertices == null) return;
            TMP_TextInfo textInfo = _text.textInfo;
            if (!HasWritableMesh(textInfo)) return;

            int meshCount = textInfo.meshInfo.Length;
            bool hadColors = false;

            for (int m = 0; m < meshCount && m < _cachedBaselineVertices.Length; m++)
            {
                Vector3[] dstVerts = textInfo.meshInfo[m].vertices;
                Vector3[] baseVerts = _cachedBaselineVertices[m];
                if (dstVerts != null && baseVerts != null && dstVerts.Length == baseVerts.Length)
                {
                    Array.Copy(baseVerts, dstVerts, baseVerts.Length);
                }

                if (_cachedBaselineColors != null && m < _cachedBaselineColors.Length)
                {
                    Color32[] dstColors = textInfo.meshInfo[m].colors32;
                    Color32[] baseColors = _cachedBaselineColors[m];
                    if (dstColors != null && baseColors != null && dstColors.Length == baseColors.Length)
                    {
                        Array.Copy(baseColors, dstColors, baseColors.Length);
                        hadColors = true;
                    }
                }
            }

            var flags = TMP_VertexDataUpdateFlags.Vertices;
            if (hadColors)
            {
                flags |= TMP_VertexDataUpdateFlags.Colors32;
            }
            _text.UpdateVertexData(flags);
        }

        private static bool HasWritableMesh(TMP_TextInfo textInfo)
        {
            if (textInfo?.meshInfo == null || textInfo.meshInfo.Length == 0) return false;
            for (int i = 0; i < textInfo.meshInfo.Length; i++)
            {
                if (textInfo.meshInfo[i].mesh == null) return false;
            }
            return true;
        }

        private void LateUpdate()
        {
            // Inspector checkbox edits can bypass SetEffectEnabled while the game is running.
            // Keep the driver state aligned here so an effect starts on the next frame even
            // when Unity does not invoke OnValidate for the serialized-field change.
            if (!_isPlaying && HasAnyEffectEnabled && isActiveAndEnabled)
            {
                Play();
            }

            if (!_isPlaying || _text == null || _cachedBaselineVertices == null || !HasAnyEffectEnabled) return;

            TMP_TextInfo textInfo = _text.textInfo;
            if (textInfo == null || textInfo.characterCount == 0 || !HasWritableMesh(textInfo)) return;

            int meshCount = textInfo.meshInfo.Length;

            // Reset current mesh buffers from baseline
            for (int m = 0; m < meshCount && m < _cachedBaselineVertices.Length; m++)
            {
                Vector3[] dstVerts = textInfo.meshInfo[m].vertices;
                Vector3[] baseVerts = _cachedBaselineVertices[m];
                if (dstVerts != null && baseVerts != null && dstVerts.Length == baseVerts.Length)
                {
                    Array.Copy(baseVerts, dstVerts, baseVerts.Length);
                }

                if (_cachedBaselineColors != null && m < _cachedBaselineColors.Length)
                {
                    Color32[] dstColors = textInfo.meshInfo[m].colors32;
                    Color32[] baseColors = _cachedBaselineColors[m];
                    if (dstColors != null && baseColors != null && dstColors.Length == baseColors.Length)
                    {
                        Array.Copy(baseColors, dstColors, baseColors.Length);
                    }
                }
            }

            int visibleCount = 0;
            int charCount = textInfo.characterCount;
            for (int i = 0; i < charCount; i++)
            {
                if (textInfo.characterInfo[i].isVisible) visibleCount++;
            }

            if (visibleCount == 0) return;

            bool hadColors = false;
            int visibleIndex = 0;

            for (int i = 0; i < charCount; i++)
            {
                TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
                if (!charInfo.isVisible) continue;

                int matIndex = charInfo.materialReferenceIndex;
                int vertIndex = charInfo.vertexIndex;

                if (matIndex >= meshCount || _cachedBaselineVertices[matIndex] == null ||
                    vertIndex + 3 >= _cachedBaselineVertices[matIndex].Length)
                {
                    visibleIndex++;
                    continue;
                }

                Vector3[] srcVerts = _cachedBaselineVertices[matIndex];
                Vector3[] dstVerts = textInfo.meshInfo[matIndex].vertices;
                Color32[] dstColors = textInfo.meshInfo[matIndex].colors32;
                Color32[] baseColors = _cachedBaselineColors != null && matIndex < _cachedBaselineColors.Length
                    ? _cachedBaselineColors[matIndex]
                    : null;

                Vector3 center = (srcVerts[vertIndex + 0] + srcVerts[vertIndex + 2]) * 0.5f;

                Vector3 totalOffset = Vector3.zero;
                float totalTiltZ = 0f;
                float maxShimmerBlend = 0f;

                if (_enableBounce)
                {
                    EvaluateBounce(visibleIndex, visibleCount, out Vector3 bounceOffset);
                    totalOffset += bounceOffset;
                }

                if (_enableBreeze)
                {
                    EvaluateBreeze(visibleIndex, visibleCount, out Vector3 breezeOffset, out float breezeTilt, out float breezeShimmer);
                    totalOffset += breezeOffset;
                    totalTiltZ += breezeTilt;
                    if (breezeShimmer > maxShimmerBlend) maxShimmerBlend = breezeShimmer;
                }

                if (_enableTurnShake)
                {
                    EvaluateTurnShake(visibleIndex, visibleCount, out Vector3 shakeOffset, out float shakeTilt);
                    totalOffset += shakeOffset;
                    totalTiltZ += shakeTilt;
                }

                if (_enableWave)
                {
                    EvaluateWave(visibleIndex, visibleCount, out Vector3 waveOffset, out float waveTilt);
                    totalOffset += waveOffset;
                    totalTiltZ += waveTilt;
                }

                Quaternion rot = Mathf.Abs(totalTiltZ) > 0.001f
                    ? Quaternion.Euler(0f, 0f, totalTiltZ)
                    : Quaternion.identity;

                for (int v = 0; v < 4; v++)
                {
                    Vector3 orig = srcVerts[vertIndex + v];
                    dstVerts[vertIndex + v] = center + totalOffset + rot * (orig - center);
                }

                if (maxShimmerBlend > 0.001f && dstColors != null && baseColors != null)
                {
                    Color32 baseColor = baseColors[vertIndex + 0];
                    Color32 targetColor = Color32.Lerp(baseColor, (Color32)_breezeShimmerColor, maxShimmerBlend);
                    for (int v = 0; v < 4; v++)
                    {
                        dstColors[vertIndex + v] = targetColor;
                    }
                    hadColors = true;
                }

                visibleIndex++;
            }

            var updateFlags = TMP_VertexDataUpdateFlags.Vertices;
            if (hadColors)
            {
                updateFlags |= TMP_VertexDataUpdateFlags.Colors32;
            }
            _text.UpdateVertexData(updateFlags);
        }

        private float CalculateMaxActiveDuration(int visibleCount)
        {
            float maxDuration = 0f;
            if (_enableBounce)
            {
                float duration = (visibleCount - 1) * _bounceStaggerDelay + _bounceUpDuration + _bounceDownDuration;
                if (duration > maxDuration) maxDuration = duration;
            }
            if (_enableBreeze)
            {
                float duration = (visibleCount - 1) * _breezeStaggerDelay + _breezeCharacterDuration;
                if (duration > maxDuration) maxDuration = duration;
            }
            if (_enableTurnShake)
            {
                float duration = (visibleCount - 1) * _turnShakeStaggerDelay + _turnShakeDuration + _turnShakeReturnDuration;
                if (duration > maxDuration) maxDuration = duration;
            }
            if (_enableWave)
            {
                float duration = (visibleCount - 1) * _waveStaggerDelay + _wavePeriod;
                if (duration > maxDuration) maxDuration = duration;
            }
            return maxDuration;
        }

        private void EvaluateBounce(int visibleIndex, int visibleCount, out Vector3 offset)
        {
            offset = Vector3.zero;
            float characterDuration = _bounceUpDuration + _bounceDownDuration;
            float localTime = GetEffectLocalTime(
                visibleIndex,
                _bounceStaggerDelay,
                (visibleCount - 1) * _bounceStaggerDelay + characterDuration,
                _bounceCycleInterval);
            if (localTime < 0f || localTime > characterDuration) return;
            if (localTime <= _bounceUpDuration)
            {
                offset.y = DOVirtual.EasedValue(0f, _bounceHeight, localTime / _bounceUpDuration, _bounceEaseUp);
                return;
            }

            float returnTime = localTime - _bounceUpDuration;
            offset.y = DOVirtual.EasedValue(_bounceHeight, 0f, returnTime / _bounceDownDuration, _bounceEaseDown);
        }

        private void EvaluateBreeze(int visibleIndex, int visibleCount, out Vector3 offset, out float tiltZ, out float shimmerBlend)
        {
            offset = Vector3.zero;
            tiltZ = 0f;
            shimmerBlend = 0f;
            float activeTime = (visibleCount - 1) * _breezeStaggerDelay + _breezeCharacterDuration;
            float localTime = GetEffectLocalTime(visibleIndex, _breezeStaggerDelay, activeTime, _breezeInterval);
            if (localTime < 0f || localTime > _breezeCharacterDuration) return;

            float progress = localTime / _breezeCharacterDuration;
            float halfProgress = progress <= 0.5f ? progress * 2f : (1f - progress) * 2f;
            float pulse = DOVirtual.EasedValue(0f, 1f, halfProgress, _breezeEase);
            offset.x = pulse * _breezeDriftX;
            offset.y = pulse * _breezeLiftY;
            tiltZ = pulse * _breezeTiltZ;
            if (_breezeShimmerEnabled) shimmerBlend = pulse * _breezeShimmerStrength;
        }

        private void EvaluateTurnShake(int visibleIndex, int visibleCount, out Vector3 offset, out float tiltZ)
        {
            offset = Vector3.zero;
            tiltZ = 0f;
            float characterDuration = _turnShakeDuration + _turnShakeReturnDuration;
            float localTime = GetEffectLocalTime(
                visibleIndex,
                _turnShakeStaggerDelay,
                (visibleCount - 1) * _turnShakeStaggerDelay + characterDuration,
                _turnShakeInterval);
            if (localTime < 0f || localTime > characterDuration) return;

            float peakAngle = (visibleIndex & 1) == 0 ? _turnShakeRotationZ : -_turnShakeRotationZ;
            if (localTime <= _turnShakeDuration)
            {
                tiltZ = DOVirtual.EasedValue(0f, peakAngle, localTime / _turnShakeDuration, _turnShakeEase);
                return;
            }

            float returnTime = localTime - _turnShakeDuration;
            tiltZ = DOVirtual.EasedValue(peakAngle, 0f, returnTime / _turnShakeReturnDuration, _turnShakeReturnEase);
        }

        private void EvaluateWave(int visibleIndex, int visibleCount, out Vector3 offset, out float tiltZ)
        {
            offset = Vector3.zero;
            tiltZ = 0f;
            float activeTime = (visibleCount - 1) * _waveStaggerDelay + _wavePeriod;
            float localTime = GetEffectLocalTime(visibleIndex, _waveStaggerDelay, activeTime, _waveInterval);
            if (localTime < 0f || localTime > _wavePeriod) return;

            float progress = DOVirtual.EasedValue(0f, 1f, localTime / _wavePeriod, _waveEase);
            float pulse = Mathf.Sin(progress * Mathf.PI);
            offset.x = pulse * _waveAmplitudeX;
            offset.y = pulse * _waveAmplitudeY;
            tiltZ = Mathf.Sin(progress * Mathf.PI * 2f) * _waveTiltZ;
        }

        private float GetEffectLocalTime(int visibleIndex, float staggerDelay, float activeTime, float interval)
        {
            float cycleDuration = Mathf.Max(0.0001f, activeTime + interval);
            float effectTime = _loop ? Mathf.Repeat(_driverTime, cycleDuration) : _driverTime;
            return effectTime - visibleIndex * staggerDelay;
        }

    }
}
