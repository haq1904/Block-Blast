using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Passive presentation View handling press squash and rebound animation for the 3D world pause button.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayWorldPauseFeedbackView : MonoBehaviour
    {
        [Header("Targets")]
        [Tooltip("The root transform animated during press.")]
        [SerializeField] private Transform _animatedRoot;

        [Header("Press Motion")]
        [Tooltip("Downward vertical distance in meters during press.")]
        [SerializeField, Min(0f)] private float _pressDepth = 0.05f;

        [Tooltip("Relative local scale squash during maximum compression.")]
        [SerializeField] private Vector3 _pressSquashScale = new Vector3(1.04f, 0.88f, 1.04f);

        [Tooltip("Compression duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _pressDownDuration = 0.07f;

        [Tooltip("Upward rebound overshoot beyond base Y in meters.")]
        [SerializeField, Min(0f)] private float _reboundOvershoot = 0.015f;

        [Tooltip("Rebound duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _reboundDuration = 0.16f;

        [Tooltip("Settling duration back to base pose in seconds.")]
        [SerializeField, Min(0.01f)] private float _settleDuration = 0.10f;

        [Header("Optional VFX")]
        [Tooltip("Optional particle systems played during press.")]
        [SerializeField] private ParticleSystem[] _particleEmitters;

        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalScale;
        private bool _baseStateCaptured;
        private Sequence _pressSequence;

        public Transform AnimatedRoot
        {
            get => _animatedRoot;
            set => _animatedRoot = value;
        }

        public ParticleSystem[] ParticleEmitters
        {
            get => _particleEmitters;
            set => _particleEmitters = value;
        }

        private void Awake()
        {
            if (_animatedRoot == null)
            {
                _animatedRoot = transform;
            }
            CaptureBaseState();
        }

        private void OnDisable()
        {
            ResetImmediate();
        }

        private void OnDestroy()
        {
            ResetImmediate();
        }

        public void CaptureBaseState()
        {
            if (_baseStateCaptured || _animatedRoot == null) return;
            _baseLocalPosition = _animatedRoot.localPosition;
            _baseLocalScale = _animatedRoot.localScale;
            _baseStateCaptured = true;
        }

        public void PlayPressFeedback()
        {
            if (_animatedRoot == null) return;
            CaptureBaseState();

            _pressSequence?.Kill();

            _pressSequence = DOTween.Sequence();
            _pressSequence.SetUpdate(true);
            _pressSequence.SetTarget(_animatedRoot);
            _pressSequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            Vector3 squashedScale = Vector3.Scale(_baseLocalScale, _pressSquashScale);
            float pressedY = _baseLocalPosition.y - _pressDepth;
            float reboundY = _baseLocalPosition.y + _reboundOvershoot;

            // Phase 1: Squash and press down
            _pressSequence.Append(_animatedRoot.DOScale(squashedScale, _pressDownDuration).SetEase(Ease.OutQuad));
            _pressSequence.Join(_animatedRoot.DOLocalMoveY(pressedY, _pressDownDuration).SetEase(Ease.OutQuad));

            // Phase 2: Rebound up with overshoot
            _pressSequence.Append(_animatedRoot.DOScale(_baseLocalScale, _reboundDuration).SetEase(Ease.OutBack));
            _pressSequence.Join(_animatedRoot.DOLocalMoveY(reboundY, _reboundDuration).SetEase(Ease.OutQuad));

            // Phase 3: Settle back to canonical Y
            _pressSequence.Append(_animatedRoot.DOLocalMoveY(_baseLocalPosition.y, _settleDuration).SetEase(Ease.InOutQuad));

            if (_particleEmitters != null)
            {
                for (int i = 0; i < _particleEmitters.Length; i++)
                {
                    if (_particleEmitters[i] != null)
                    {
                        _particleEmitters[i].Play();
                    }
                }
            }
        }

        public void ResetImmediate()
        {
            _pressSequence?.Kill();
            _pressSequence = null;

            if (_baseStateCaptured && _animatedRoot != null)
            {
                _animatedRoot.localPosition = _baseLocalPosition;
                _animatedRoot.localScale = _baseLocalScale;
            }

            if (_particleEmitters != null)
            {
                for (int i = 0; i < _particleEmitters.Length; i++)
                {
                    if (_particleEmitters[i] != null)
                    {
                        _particleEmitters[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }
        }
    }
}
