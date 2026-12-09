using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockBlast.Features.UI.Animation
{
    /// <summary>
    /// Provides punch scale (Style A) elastic feedback when a UI button is pressed.
    /// Operates on unscaled time and cleans up tweens safely.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIButtonFeedbackView : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private RectTransform _target;
        [SerializeField, Range(0.02f, 0.3f)] private float _punchMagnitude = 0.12f;
        [SerializeField, Range(0.05f, 0.5f)] private float _duration = 0.2f;
        [SerializeField, Range(1, 15)] private int _vibrato = 6;
        [SerializeField, Range(0f, 1f)] private float _elasticity = 0.5f;
        [SerializeField] private bool _ignoreTimeScale = true;

        private Vector3 _initialScale = Vector3.one;
        private Selectable _selectable;
        private bool _isInitialized;

        public RectTransform Target => _target;
        public float PunchMagnitude => _punchMagnitude;
        public float Duration => _duration;
        public Vector3 InitialScale => _initialScale;
        public bool IsPunching => _target != null && DOTween.IsTweening(_target);

        private void Awake()
        {
            InitializeTarget();
        }

        private void OnEnable()
        {
            if (!_isInitialized)
            {
                InitializeTarget();
            }
        }

        public void InitializeTarget()
        {
            if (_target == null)
            {
                _target = transform as RectTransform;
            }

            if (_selectable == null)
            {
                _selectable = GetComponent<Selectable>();
            }

            if (_target != null)
            {
                _initialScale = _target.localScale;
                _isInitialized = true;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable == null)
            {
                _selectable = GetComponent<Selectable>();
            }

            if (_selectable != null && !_selectable.IsInteractable())
            {
                return;
            }

            PlayPunchFeedback();
        }

        public void PlayPunchFeedback()
        {
            if (_target == null)
            {
                InitializeTarget();
                if (_target == null) return;
            }

            _target.DOKill();
            _target.localScale = _initialScale;

            Vector3 punch = Vector3.Scale(_initialScale, Vector3.one * _punchMagnitude);
            _target.DOPunchScale(punch, _duration, _vibrato, _elasticity)
                   .SetUpdate(_ignoreTimeScale)
                   .SetTarget(_target)
                   .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }

        private void OnDisable()
        {
            if (_target == null) return;
            _target.DOKill();
            if (_isInitialized)
            {
                _target.localScale = _initialScale;
            }
        }
    }
}
