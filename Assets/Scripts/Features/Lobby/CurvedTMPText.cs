using TMPro;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Bends TMP glyphs along a shallow upward curve without changing the text layout.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class CurvedTMPText : MonoBehaviour
    {
        [Header("Curve")]
        [Tooltip("Vertical lift, in local text units, at the centre of each line.")]
        [SerializeField, Min(0f)] private float _curveHeight = 22f;

        [Tooltip("Maximum glyph rotation in degrees at either end of the curve.")]
        [SerializeField, Range(0f, 15f)] private float _maxEdgeRotation = 5f;

        private TMP_Text _text;
        private bool _isRefreshing;

        private void Awake()
        {
            CacheText();
        }

        private void OnEnable()
        {
            CacheText();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(HandleTextChanged);
            Refresh();
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
            RestoreTextMesh();
        }

        private void OnValidate()
        {
            _curveHeight = Mathf.Max(0f, _curveHeight);
            _maxEdgeRotation = Mathf.Clamp(_maxEdgeRotation, 0f, 15f);
            Refresh();
        }

        private void OnRectTransformDimensionsChange()
        {
            Refresh();
        }

        public void Refresh()
        {
            CacheText();
            if (_text == null || !isActiveAndEnabled || _isRefreshing) return;

            _isRefreshing = true;
            try
            {
                _text.ForceMeshUpdate();
                TMP_TextInfo textInfo = _text.textInfo;
                if (textInfo == null || textInfo.characterCount == 0) return;

                for (int lineIndex = 0; lineIndex < textInfo.lineCount; lineIndex++)
                {
                    CurveLine(textInfo, textInfo.lineInfo[lineIndex]);
                }

                _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        private void CurveLine(TMP_TextInfo textInfo, TMP_LineInfo lineInfo)
        {
            int firstCharacter = lineInfo.firstCharacterIndex;
            int lastCharacter = lineInfo.lastCharacterIndex;
            if (firstCharacter < 0 || lastCharacter < firstCharacter) return;

            float minX = textInfo.characterInfo[firstCharacter].origin;
            float maxX = textInfo.characterInfo[lastCharacter].xAdvance;
            float width = maxX - minX;
            if (width <= Mathf.Epsilon) return;

            for (int characterIndex = firstCharacter; characterIndex <= lastCharacter; characterIndex++)
            {
                TMP_CharacterInfo character = textInfo.characterInfo[characterIndex];
                if (!character.isVisible) continue;

                int materialIndex = character.materialReferenceIndex;
                int vertexIndex = character.vertexIndex;
                Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;
                if (vertexIndex < 0 || vertexIndex + 3 >= vertices.Length) continue;

                Vector3 centre = (vertices[vertexIndex] + vertices[vertexIndex + 2]) * 0.5f;
                float normalizedX = Mathf.InverseLerp(minX, maxX, centre.x) * 2f - 1f;
                float verticalOffset = _curveHeight * (1f - normalizedX * normalizedX);
                float tangentDegrees = Mathf.Atan((-4f * _curveHeight * normalizedX) / width) * Mathf.Rad2Deg;
                float rotation = Mathf.Clamp(tangentDegrees, -_maxEdgeRotation, _maxEdgeRotation);
                Quaternion glyphRotation = Quaternion.Euler(0f, 0f, rotation);

                for (int vertexOffset = 0; vertexOffset < 4; vertexOffset++)
                {
                    Vector3 localVertex = vertices[vertexIndex + vertexOffset] - centre;
                    vertices[vertexIndex + vertexOffset] = centre + glyphRotation * localVertex + Vector3.up * verticalOffset;
                }
            }
        }

        private void RestoreTextMesh()
        {
            if (_text == null) return;

            _text.ForceMeshUpdate();
            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        private void HandleTextChanged(Object changedObject)
        {
            if (changedObject == _text)
            {
                Refresh();
            }
        }

        private void CacheText()
        {
            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }
        }
    }
}
