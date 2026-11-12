using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Animates 3D World TextMeshPro characters in a sequential wave-bounce effect.
    /// Operates directly on the TMP vertex buffer with zero per-frame GC allocations.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class TMPWorldCharacterBounceView : MonoBehaviour
    {
        [Header("Bounce Settings")]
        [Tooltip("Peak vertical bounce height from local text base in world/text units.")]
        [SerializeField, Min(0.01f)] private float _bounceHeight = 1.0f;

        [Tooltip("Total duration for a single character to jump up and land.")]
        [SerializeField, Range(0.1f, 1.5f)] private float _characterBounceDuration = 0.35f;

        [Tooltip("Delay between successive characters starting their bounce.")]
        [SerializeField, Range(0.01f, 0.5f)] private float _staggerDelay = 0.08f;

        [Tooltip("Cooldown interval in seconds before the next wave starts.")]
        [SerializeField, Min(0.1f)] private float _intervalBetweenWaves = 3.0f;

        [Header("Easing")]
        [SerializeField] private Ease _bounceEaseUp = Ease.OutQuad;
        [SerializeField] private Ease _bounceEaseDown = Ease.InQuad;

        [Header("Runtime Options")]
        [SerializeField] private bool _autoPlay = true;
        [SerializeField] private bool _useUnscaledTime = true;

        private TMP_Text _text;
        private Sequence _waveSequence;
        private float[] _charYOffsets;
        private Vector3[][] _cachedBaselineVertices;
        private bool _isAnimating;

        public float BounceHeight
        {
            get => _bounceHeight;
            set => _bounceHeight = Mathf.Max(0.01f, value);
        }

        public float CharacterBounceDuration
        {
            get => _characterBounceDuration;
            set => _characterBounceDuration = Mathf.Max(0.05f, value);
        }

        public float StaggerDelay
        {
            get => _staggerDelay;
            set => _staggerDelay = Mathf.Max(0.01f, value);
        }

        public float IntervalBetweenWaves
        {
            get => _intervalBetweenWaves;
            set => _intervalBetweenWaves = Mathf.Max(0.1f, value);
        }

        public bool IsAnimating => _isAnimating;

        private void Awake()
        {
            EnsureTextComponent();
        }

        private void OnEnable()
        {
            EnsureTextComponent();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(HandleTextChanged);

            if (_autoPlay)
            {
                PlayWaveAnimation();
            }
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
            StopWaveAnimation(resetVertices: true);
        }

        private void HandleTextChanged(UnityEngine.Object changedObject)
        {
            if (changedObject == _text && isActiveAndEnabled)
            {
                PlayWaveAnimation();
            }
        }

        private void EnsureTextComponent()
        {
            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }
        }

        /// <summary>
        /// Builds and starts a continuous looped wave bounce sequence across all visible characters.
        /// Caches baseline vertices once at startup to avoid per-frame ForceMeshUpdate allocations.
        /// </summary>
        public void PlayWaveAnimation()
        {
            StopWaveAnimation(resetVertices: true);
            EnsureTextComponent();
            if (_text == null) return;

            _text.ForceMeshUpdate();
            TMP_TextInfo textInfo = _text.textInfo;
            if (textInfo == null || textInfo.characterCount == 0) return;

            CacheBaselineVertices(textInfo);

            int charCount = textInfo.characterCount;
            if (_charYOffsets == null || _charYOffsets.Length != charCount)
            {
                _charYOffsets = new float[charCount];
            }
            else
            {
                Array.Clear(_charYOffsets, 0, _charYOffsets.Length);
            }

            _waveSequence = DOTween.Sequence();
            _waveSequence.SetTarget(this);
            _waveSequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);
            _waveSequence.SetUpdate(_useUnscaledTime);

            float halfDuration = _characterBounceDuration * 0.45f;
            float returnDuration = _characterBounceDuration * 0.55f;

            int visibleIndex = 0;
            for (int i = 0; i < charCount; i++)
            {
                if (!textInfo.characterInfo[i].isVisible) continue;

                int capturedIndex = i;
                float startTime = visibleIndex * _staggerDelay;

                _waveSequence.Insert(startTime,
                    DOTween.To(() => _charYOffsets[capturedIndex], val => _charYOffsets[capturedIndex] = val, _bounceHeight, halfDuration)
                           .SetEase(_bounceEaseUp));

                _waveSequence.Insert(startTime + halfDuration,
                    DOTween.To(() => _charYOffsets[capturedIndex], val => _charYOffsets[capturedIndex] = val, 0f, returnDuration)
                           .SetEase(_bounceEaseDown));

                visibleIndex++;
            }

            if (visibleIndex == 0)
            {
                _waveSequence.Kill();
                _waveSequence = null;
                return;
            }

            _waveSequence.OnUpdate(ApplyOffsetsToMesh);
            _waveSequence.AppendInterval(_intervalBetweenWaves);
            _waveSequence.SetLoops(-1);
            _isAnimating = true;
        }

        private void CacheBaselineVertices(TMP_TextInfo textInfo)
        {
            int meshCount = textInfo.meshInfo.Length;
            if (_cachedBaselineVertices == null || _cachedBaselineVertices.Length != meshCount)
            {
                _cachedBaselineVertices = new Vector3[meshCount][];
            }

            for (int m = 0; m < meshCount; m++)
            {
                Vector3[] sourceVertices = textInfo.meshInfo[m].vertices;
                if (sourceVertices == null) continue;

                if (_cachedBaselineVertices[m] == null || _cachedBaselineVertices[m].Length != sourceVertices.Length)
                {
                    _cachedBaselineVertices[m] = new Vector3[sourceVertices.Length];
                }

                Array.Copy(sourceVertices, _cachedBaselineVertices[m], sourceVertices.Length);
            }
        }

        private void ApplyOffsetsToMesh()
        {
            if (_text == null || _charYOffsets == null || _cachedBaselineVertices == null) return;

            TMP_TextInfo textInfo = _text.textInfo;
            if (textInfo == null) return;

            // Restore baseline vertices from cache without running ForceMeshUpdate
            int meshCount = textInfo.meshInfo.Length;
            for (int m = 0; m < meshCount && m < _cachedBaselineVertices.Length; m++)
            {
                Vector3[] targetVertices = textInfo.meshInfo[m].vertices;
                Vector3[] baseline = _cachedBaselineVertices[m];
                if (targetVertices != null && baseline != null && targetVertices.Length == baseline.Length)
                {
                    Array.Copy(baseline, targetVertices, baseline.Length);
                }
            }

            // Apply character Y offsets
            int charCount = textInfo.characterCount;
            for (int i = 0; i < charCount && i < _charYOffsets.Length; i++)
            {
                TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
                if (!charInfo.isVisible) continue;

                float yOffset = _charYOffsets[i];
                if (Mathf.Abs(yOffset) <= 0.0001f) continue;

                int matIndex = charInfo.materialReferenceIndex;
                int vertIndex = charInfo.vertexIndex;

                if (matIndex >= meshCount) continue;
                Vector3[] vertices = textInfo.meshInfo[matIndex].vertices;
                if (vertices == null || vertIndex < 0 || vertIndex + 3 >= vertices.Length) continue;

                Vector3 offset = Vector3.up * yOffset;
                vertices[vertIndex + 0] += offset;
                vertices[vertIndex + 1] += offset;
                vertices[vertIndex + 2] += offset;
                vertices[vertIndex + 3] += offset;
            }

            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        /// <summary>
        /// Stops the wave bounce sequence and resets vertices to baseline.
        /// </summary>
        public void StopWaveAnimation(bool resetVertices = true)
        {
            if (_waveSequence != null)
            {
                _waveSequence.Kill();
                _waveSequence = null;
            }

            _isAnimating = false;

            if (resetVertices && _text != null && _cachedBaselineVertices != null)
            {
                TMP_TextInfo textInfo = _text.textInfo;
                if (textInfo != null)
                {
                    int meshCount = textInfo.meshInfo.Length;
                    for (int m = 0; m < meshCount && m < _cachedBaselineVertices.Length; m++)
                    {
                        Vector3[] targetVertices = textInfo.meshInfo[m].vertices;
                        Vector3[] baseline = _cachedBaselineVertices[m];
                        if (targetVertices != null && baseline != null && targetVertices.Length == baseline.Length)
                        {
                            Array.Copy(baseline, targetVertices, baseline.Length);
                        }
                    }
                    _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
                }
            }
        }
    }
}
