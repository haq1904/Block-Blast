using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    public enum DecorScaleMode
    {
        ScaleUpThenSettle = 0,
        ScaleDownThenSettle = 1,
        RandomAlternating = 2
    }

    public enum DecorMotionSelectionMode
    {
        PlayAllEnabled = 0,
        PlayRandomEnabledOne = 1,
        SequentialCycle = 2
    }

    /// <summary>
    /// Passive presentation component driving natural, independent staggered idle motions
    /// (scale bounce, decelerating Y-spin, and back-and-forth sway) on 3D decor objects.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldDecorMotionView : MonoBehaviour
    {
        [Header("Timing & Stagger (Independent Intervals)")]
        [Tooltip("Minimum initial delay before the first motion starts.")]
        [SerializeField] private float _initialDelayMin = 0.2f;

        [Tooltip("Maximum initial delay before the first motion starts.")]
        [SerializeField] private float _initialDelayMax = 2.5f;

        [Tooltip("Minimum wait interval between motion cycles.")]
        [SerializeField] private float _minInterval = 3.5f;

        [Tooltip("Maximum wait interval between motion cycles.")]
        [SerializeField] private float _maxInterval = 6.5f;

        [Header("Motion Selection")]
        [Tooltip("How multiple enabled motions are chosen per cycle.")]
        [SerializeField] private DecorMotionSelectionMode _selectionMode = DecorMotionSelectionMode.PlayRandomEnabledOne;

        [Header("Scale Motion")]
        [SerializeField] private bool _enableScaleMotion = true;
        [SerializeField] private DecorScaleMode _scaleMode = DecorScaleMode.ScaleUpThenSettle;
        [Range(1.02f, 2.0f)]
        [SerializeField] private float _scaleUpMultiplier = 1.15f;
        [Range(0.2f, 0.98f)]
        [SerializeField] private float _scaleDownMultiplier = 0.85f;
        [SerializeField] private float _scaleDuration = 0.65f;
        [SerializeField] private Ease _scalePeakEase = Ease.OutQuad;
        [SerializeField] private Ease _scaleSettleEase = Ease.OutBack;

        [Header("Y Spin Motion (Fast start, slowing down)")]
        [SerializeField] private bool _enableYSpinMotion = false;
        [Tooltip("Rotation angle in degrees around Y axis (e.g. 360).")]
        [SerializeField] private float _spinAngle = 360f;
        [SerializeField] private float _spinDuration = 1.25f;
        [Tooltip("Deceleration curve: fast onset, smooth landing.")]
        [SerializeField] private Ease _spinEase = Ease.OutQuart;
        [SerializeField] private bool _randomizeSpinDirection = true;

        [Header("Y Sway Motion (Back-and-forth oscillation)")]
        [SerializeField] private bool _enableYSwayMotion = false;
        [Tooltip("Peak sway swing angle in degrees around Y axis.")]
        [SerializeField] private float _swayAngle = 14f;
        [SerializeField] private float _swayDuration = 0.85f;

        private Vector3 _canonicalLocalScale = Vector3.one;
        private Quaternion _canonicalLocalRotation = Quaternion.identity;
        private bool _isCanonicalCached;
        private Sequence _activeSequence;
        private int _sequentialIndex;

        public bool EnableScaleMotion
        {
            get => _enableScaleMotion;
            set => _enableScaleMotion = value;
        }

        public bool EnableYSpinMotion
        {
            get => _enableYSpinMotion;
            set => _enableYSpinMotion = value;
        }

        public bool EnableYSwayMotion
        {
            get => _enableYSwayMotion;
            set => _enableYSwayMotion = value;
        }

        public DecorScaleMode ScaleMode
        {
            get => _scaleMode;
            set => _scaleMode = value;
        }

        public DecorMotionSelectionMode SelectionMode
        {
            get => _selectionMode;
            set => _selectionMode = value;
        }

        private void Awake()
        {
            CacheCanonicalTransform();
        }

        private void OnEnable()
        {
            CacheCanonicalTransform();
            ResetToCanonical();
            ScheduleNextMotion(isInitial: true);
        }

        private void OnDisable()
        {
            KillActiveSequence();
            ResetToCanonical();
        }

        private void OnDestroy()
        {
            KillActiveSequence();
        }

        public void ScheduleNextMotion(bool isInitial = false)
        {
            CacheCanonicalTransform();
            KillActiveSequence();
            if (!isActiveAndEnabled) return;

            float waitTime = isInitial
                ? Random.Range(_initialDelayMin, _initialDelayMax)
                : Random.Range(_minInterval, _maxInterval);

            Sequence timerSeq = DOTween.Sequence();
            timerSeq.SetTarget(gameObject);
            timerSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);
            timerSeq.AppendInterval(Mathf.Max(0.01f, waitTime));
            timerSeq.AppendCallback(TriggerMotion);

            _activeSequence = timerSeq;
        }

        public void TriggerMotion()
        {
            CacheCanonicalTransform();
            KillActiveSequence();
            if (!isActiveAndEnabled) return;

            List<int> availableMotions = GetAvailableMotionIndices();
            if (availableMotions.Count == 0)
            {
                ScheduleNextMotion(isInitial: false);
                return;
            }

            Sequence motionSeq = DOTween.Sequence();
            motionSeq.SetTarget(gameObject);
            motionSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            switch (_selectionMode)
            {
                case DecorMotionSelectionMode.PlayAllEnabled:
                    if (_enableScaleMotion) motionSeq.Join(CreateScaleTween());
                    if (_enableYSpinMotion) motionSeq.Join(CreateYSpinTween());
                    if (_enableYSwayMotion) motionSeq.Join(CreateYSwayTween());
                    break;

                case DecorMotionSelectionMode.PlayRandomEnabledOne:
                    int picked = availableMotions[Random.Range(0, availableMotions.Count)];
                    motionSeq.Append(CreateMotionByIndex(picked));
                    break;

                case DecorMotionSelectionMode.SequentialCycle:
                    _sequentialIndex = (_sequentialIndex + 1) % availableMotions.Count;
                    int current = availableMotions[_sequentialIndex];
                    motionSeq.Append(CreateMotionByIndex(current));
                    break;
            }

            motionSeq.OnComplete(() =>
            {
                ResetToCanonical();
                ScheduleNextMotion(isInitial: false);
            });

            _activeSequence = motionSeq;
        }

        private Tween CreateMotionByIndex(int index)
        {
            return index switch
            {
                0 => CreateScaleTween(),
                1 => CreateYSpinTween(),
                2 => CreateYSwayTween(),
                _ => CreateScaleTween()
            };
        }

        private List<int> GetAvailableMotionIndices()
        {
            var list = new List<int>(3);
            if (_enableScaleMotion) list.Add(0);
            if (_enableYSpinMotion) list.Add(1);
            if (_enableYSwayMotion) list.Add(2);
            return list;
        }

        private Tween CreateScaleTween()
        {
            float mult = _scaleMode switch
            {
                DecorScaleMode.ScaleUpThenSettle => _scaleUpMultiplier,
                DecorScaleMode.ScaleDownThenSettle => _scaleDownMultiplier,
                DecorScaleMode.RandomAlternating => Random.value > 0.5f ? _scaleUpMultiplier : _scaleDownMultiplier,
                _ => _scaleUpMultiplier
            };

            Vector3 peakScale = _canonicalLocalScale * mult;
            float riseTime = _scaleDuration * 0.35f;
            float settleTime = _scaleDuration * 0.65f;

            Sequence seq = DOTween.Sequence();
            seq.SetTarget(gameObject);
            seq.SetLink(gameObject, LinkBehaviour.KillOnDisable);
            seq.Append(transform.DOScale(peakScale, riseTime).SetEase(_scalePeakEase).SetTarget(gameObject));
            seq.Append(transform.DOScale(_canonicalLocalScale, settleTime).SetEase(_scaleSettleEase).SetTarget(gameObject));
            return seq;
        }

        private Tween CreateYSpinTween()
        {
            float dir = (_randomizeSpinDirection && Random.value > 0.5f) ? -1f : 1f;
            Vector3 targetEuler = _canonicalLocalRotation.eulerAngles + new Vector3(0f, _spinAngle * dir, 0f);

            return transform.DOLocalRotate(targetEuler, _spinDuration, RotateMode.FastBeyond360)
                .SetEase(_spinEase)
                .SetTarget(gameObject);
        }

        private Tween CreateYSwayTween()
        {
            float side = Random.value > 0.5f ? 1f : -1f;
            Vector3 originalEuler = _canonicalLocalRotation.eulerAngles;
            Vector3 rightEuler = originalEuler + new Vector3(0f, _swayAngle * side, 0f);
            Vector3 leftEuler = originalEuler + new Vector3(0f, -_swayAngle * side * 0.65f, 0f);

            float part = _swayDuration / 3f;

            Sequence seq = DOTween.Sequence();
            seq.SetTarget(gameObject);
            seq.SetLink(gameObject, LinkBehaviour.KillOnDisable);
            seq.Append(transform.DOLocalRotate(rightEuler, part).SetEase(Ease.OutQuad).SetTarget(gameObject));
            seq.Append(transform.DOLocalRotate(leftEuler, part).SetEase(Ease.InOutSine).SetTarget(gameObject));
            seq.Append(transform.DOLocalRotate(originalEuler, part).SetEase(Ease.OutQuad).SetTarget(gameObject));
            return seq;
        }

        public void CacheCanonicalTransform()
        {
            if (!_isCanonicalCached)
            {
                _canonicalLocalScale = transform.localScale;
                _canonicalLocalRotation = transform.localRotation;
                _isCanonicalCached = true;
            }
        }

        private void ResetToCanonical()
        {
            if (_isCanonicalCached)
            {
                transform.DOKill();
                transform.localScale = _canonicalLocalScale;
                transform.localRotation = _canonicalLocalRotation;
            }
        }

        private void KillActiveSequence()
        {
            if (_activeSequence != null && _activeSequence.IsActive())
            {
                _activeSequence.Kill();
                _activeSequence = null;
            }
            transform.DOKill();
        }
    }
}
