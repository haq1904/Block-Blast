using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.UI.Animation
{
    /// <summary>
    /// Passive presentation View managing animated overlay transitions via CanvasGroup fade
    /// and optional scale punch using unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIPanelTransitionView : MonoBehaviour
    {
        [Tooltip("The CanvasGroup controlling panel alpha and raycast blocking.")]
        [SerializeField] private CanvasGroup _canvasGroup;

        [Tooltip("Optional animated RectTransform for scale transition. Defaults to this transform.")]
        [SerializeField] private RectTransform _panel;

        [Tooltip("Optional delay in seconds before the show transition begins.")]
        [SerializeField, Min(0f)] private float _showDelay;

        [Tooltip("Duration in seconds for the show (fade-in) transition.")]
        [SerializeField, Min(0.01f)] private float _showDuration = 0.18f;

        [Tooltip("Duration in seconds for the hide (fade-out) transition.")]
        [SerializeField, Min(0.01f)] private float _hideDuration = 0.14f;

        [Tooltip("Starting scale when hidden. Set to 1 for alpha-only fade transition.")]
        [SerializeField, Range(0.7f, 1f)] private float _hiddenScale = 1f;

        private Vector3 _initialScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _isInitialized;
        private Sequence _sequence;

        public CanvasGroup CanvasGroup
        {
            get => _canvasGroup;
            set => _canvasGroup = value;
        }

        public RectTransform Panel
        {
            get => _panel;
            set => _panel = value;
        }

        public float ShowDelay
        {
            get => _showDelay;
            set => _showDelay = Mathf.Max(0f, value);
        }

        public float ShowDuration
        {
            get => _showDuration;
            set => _showDuration = Mathf.Max(0.01f, value);
        }

        public float HideDuration
        {
            get => _hideDuration;
            set => _hideDuration = Mathf.Max(0.01f, value);
        }

        public float HiddenScale
        {
            get => _hiddenScale;
            set => _hiddenScale = Mathf.Clamp(value, 0.7f, 1f);
        }

        public bool IsTransitioning => _sequence != null && _sequence.IsActive() && _sequence.IsPlaying();

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDisable()
        {
            KillSequence();
            if (_panel != null && _baseScaleCaptured)
            {
                _panel.localScale = _initialScale;
            }
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }
        }

        private void OnDestroy()
        {
            KillSequence();
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;

            if (_panel == null)
            {
                _panel = transform as RectTransform;
            }
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }
            if (_panel != null && !_baseScaleCaptured)
            {
                _initialScale = _panel.localScale;
                _baseScaleCaptured = true;
            }

            _isInitialized = true;
        }

        public void Show()
        {
            EnsureInitialized();
            KillSequence();

            gameObject.SetActive(true);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = true;
            }

            bool animateScale = _hiddenScale < 0.999f && _panel != null;
            if (animateScale)
            {
                _panel.localScale = _initialScale * _hiddenScale;
            }
            else if (_panel != null && _baseScaleCaptured)
            {
                _panel.localScale = _initialScale;
            }

            _sequence = DOTween.Sequence();
            _sequence.SetUpdate(true);
            _sequence.SetTarget(gameObject);
            _sequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (_showDelay > 0f)
            {
                _sequence.AppendInterval(_showDelay);
            }

            if (_canvasGroup != null)
            {
                var fadeTween = _canvasGroup.DOFade(1f, _showDuration).SetEase(Ease.OutQuad);
                if (_showDelay > 0f)
                {
                    _sequence.Append(fadeTween);
                }
                else
                {
                    _sequence.Join(fadeTween);
                }
            }

            if (animateScale)
            {
                var scaleTween = _panel.DOScale(_initialScale, _showDuration).SetEase(Ease.OutBack);
                if (_canvasGroup == null && _showDelay > 0f)
                {
                    _sequence.Append(scaleTween);
                }
                else
                {
                    _sequence.Join(scaleTween);
                }
            }

            _sequence.OnComplete(() =>
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.interactable = true;
                    _canvasGroup.blocksRaycasts = true;
                }
            });
        }

        public void Hide()
        {
            EnsureInitialized();
            KillSequence();

            if (!gameObject.activeSelf)
            {
                return;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = false;
                // Keep blocking raycasts during fade-out to prevent input bleed to gameplay
                _canvasGroup.blocksRaycasts = true;
            }

            bool animateScale = _hiddenScale < 0.999f && _panel != null;

            _sequence = DOTween.Sequence();
            _sequence.SetUpdate(true);
            _sequence.SetTarget(gameObject);
            _sequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (_canvasGroup != null)
            {
                _sequence.Join(_canvasGroup.DOFade(0f, _hideDuration).SetEase(Ease.InQuad));
            }

            if (animateScale)
            {
                _sequence.Join(_panel.DOScale(_initialScale * _hiddenScale, _hideDuration).SetEase(Ease.InQuad));
            }

            _sequence.OnComplete(() =>
            {
                SetImmediate(false);
            });
        }

        public void SetImmediate(bool isVisible)
        {
            EnsureInitialized();
            KillSequence();

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = isVisible ? 1f : 0f;
                _canvasGroup.interactable = isVisible;
                _canvasGroup.blocksRaycasts = isVisible;
            }

            if (_panel != null && _baseScaleCaptured)
            {
                _panel.localScale = isVisible ? _initialScale : (_hiddenScale < 0.999f ? _initialScale * _hiddenScale : _initialScale);
            }

            gameObject.SetActive(isVisible);
        }

        public void KillSequence()
        {
            _sequence?.Kill();
            _sequence = null;

            if (_panel != null)
            {
                _panel.DOKill();
            }
            if (_canvasGroup != null)
            {
                _canvasGroup.DOKill();
            }
        }
    }
}
