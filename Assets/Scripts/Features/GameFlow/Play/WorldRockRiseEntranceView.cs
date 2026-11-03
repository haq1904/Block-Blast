using DG.Tweening;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// World-owned passive presentation View playing a smooth, proportional rise entrance
    /// for the three trail rocks when PlayObjects activates.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldRockRiseEntranceView : MonoBehaviour
    {
        private const int RockCount = 3;

        [Header("Rocks")]
        [Tooltip("Trail rocks ordered by entrance timing: center (0), left (1), right (2).")]
        [SerializeField] private Transform[] _rocks = new Transform[RockCount];

        [Header("Timing")]
        [Tooltip("Delay before the center rock starts rising after activation.")]
        [SerializeField, Min(0f)] private float _initialDelay = 0.15f;

        [Tooltip("Stagger delay between center, left, and right rocks.")]
        [SerializeField, Min(0f)] private float _stagger = 0.08f;

        [Tooltip("Local-space vertical rise distance below canonical position.")]
        [SerializeField, Min(0f)] private float _riseDistance = 1.25f;

        [Tooltip("Duration of the upward rise motion for each rock.")]
        [SerializeField, Min(0.01f)] private float _riseDuration = 0.38f;

        [Tooltip("Duration of the gentle scale settle back to canonical scale.")]
        [SerializeField, Min(0.01f)] private float _settleDuration = 0.14f;

        [Header("Proportional Scale")]
        [Tooltip("Proportional scale factor applied to canonical scale while buried (< 1.0).")]
        [SerializeField, Range(0.5f, 1f)] private float _startScaleFactor = 0.85f;

        [Tooltip("Proportional peak scale factor reached at the top of the rise (> 1.0).")]
        [SerializeField, Range(1f, 1.3f)] private float _peakScaleFactor = 1.05f;

        [Header("Rotation Tilt")]
        [Tooltip("Local roll tilt angle applied to left and right rocks while buried.")]
        [SerializeField, Min(0f)] private float _tiltAngle = 4f;

        private Sequence _entranceSequence;
        private Vector3[] _canonicalLocalPositions;
        private Quaternion[] _canonicalLocalRotations;
        private Vector3[] _canonicalLocalScales;
        private bool _isConfigured;
        private bool _hasPlayed;

        public Transform[] Rocks
        {
            get => _rocks;
            set => _rocks = value;
        }

        public float InitialDelay { get => _initialDelay; set => _initialDelay = Mathf.Max(0f, value); }
        public float Stagger { get => _stagger; set => _stagger = Mathf.Max(0f, value); }
        public float RiseDistance { get => _riseDistance; set => _riseDistance = Mathf.Max(0f, value); }
        public float RiseDuration { get => _riseDuration; set => _riseDuration = Mathf.Max(0.01f, value); }
        public float SettleDuration { get => _settleDuration; set => _settleDuration = Mathf.Max(0.01f, value); }
        public float StartScaleFactor { get => _startScaleFactor; set => _startScaleFactor = Mathf.Clamp(value, 0.5f, 1f); }
        public float PeakScaleFactor { get => _peakScaleFactor; set => _peakScaleFactor = Mathf.Clamp(value, 1f, 1.3f); }
        public float TiltAngle { get => _tiltAngle; set => _tiltAngle = Mathf.Max(0f, value); }
        public bool HasPlayed => _hasPlayed;

        private void Awake()
        {
            EnsureCanonicalPosesCached();
            if (_isConfigured)
            {
                ApplyBuriedPosesSynchronous();
            }
        }

        private void OnEnable()
        {
            if (!EnsureCanonicalPosesCached())
            {
                return;
            }

            if (_hasPlayed)
            {
                return;
            }

            _hasPlayed = true;
            PlayEntrance();
        }

        private void OnDisable()
        {
            KillEntranceAndRestore();
            _hasPlayed = false;
        }

        private void OnDestroy()
        {
            KillEntranceAndRestore();
            _hasPlayed = false;
        }

        public void PlayEntrance()
        {
            KillEntranceAndRestore();
            ApplyBuriedPosesSynchronous();

            _entranceSequence = DOTween.Sequence();
            _entranceSequence.SetTarget(gameObject);
            _entranceSequence.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            for (int index = 0; index < RockCount; index++)
            {
                InsertRockEntrance(index, _initialDelay + index * _stagger);
            }

            _entranceSequence.OnComplete(() =>
            {
                RestoreCanonicalPoses();
                _entranceSequence = null;
            });
        }

        public bool EnsureCanonicalPosesCached()
        {
            if (_isConfigured && _canonicalLocalPositions != null)
            {
                return true;
            }

            if (_rocks == null || _rocks.Length != RockCount)
            {
                Debug.LogError($"[{nameof(WorldRockRiseEntranceView)}] Exactly {RockCount} rock transforms are required.", this);
                _isConfigured = false;
                return false;
            }

            _canonicalLocalPositions = new Vector3[RockCount];
            _canonicalLocalRotations = new Quaternion[RockCount];
            _canonicalLocalScales = new Vector3[RockCount];

            for (int index = 0; index < RockCount; index++)
            {
                Transform rock = _rocks[index];
                if (rock == null)
                {
                    Debug.LogError($"[{nameof(WorldRockRiseEntranceView)}] Rock target at index {index} is missing.", this);
                    _isConfigured = false;
                    return false;
                }

                for (int prev = 0; prev < index; prev++)
                {
                    if (rock == _rocks[prev])
                    {
                        Debug.LogError($"[{nameof(WorldRockRiseEntranceView)}] Rock targets must not be duplicated.", this);
                        _isConfigured = false;
                        return false;
                    }
                }

                _canonicalLocalPositions[index] = rock.localPosition;
                _canonicalLocalRotations[index] = rock.localRotation;
                _canonicalLocalScales[index] = rock.localScale;
            }

            _isConfigured = true;
            return true;
        }

        private void ApplyBuriedPosesSynchronous()
        {
            if (!_isConfigured) return;

            for (int index = 0; index < RockCount; index++)
            {
                Transform rock = _rocks[index];
                if (rock == null) continue;

                rock.DOKill();
                rock.localPosition = new Vector3(
                    _canonicalLocalPositions[index].x,
                    _canonicalLocalPositions[index].y - _riseDistance,
                    _canonicalLocalPositions[index].z);
                rock.localScale = _canonicalLocalScales[index] * _startScaleFactor;
                rock.localRotation = _canonicalLocalRotations[index] * Quaternion.Euler(0f, 0f, GetBuriedTilt(index));
            }
        }

        private void InsertRockEntrance(int index, float startTime)
        {
            Transform rock = _rocks[index];
            if (rock == null) return;

            rock.DOKill();
            float settleStartTime = startTime + _riseDuration;
            Vector3 peakScale = _canonicalLocalScales[index] * _peakScaleFactor;

            _entranceSequence.Insert(
                startTime,
                rock.DOLocalMoveY(_canonicalLocalPositions[index].y, _riseDuration).SetEase(Ease.OutCubic));

            _entranceSequence.Insert(
                startTime,
                rock.DOLocalRotateQuaternion(_canonicalLocalRotations[index], _riseDuration).SetEase(Ease.OutSine));

            _entranceSequence.Insert(
                startTime,
                rock.DOScale(peakScale, _riseDuration).SetEase(Ease.OutSine));

            _entranceSequence.Insert(
                settleStartTime,
                rock.DOScale(_canonicalLocalScales[index], _settleDuration).SetEase(Ease.InOutSine));
        }

        private float GetBuriedTilt(int index)
        {
            // Center = 0, Left = -tilt, Right = +tilt
            return index switch
            {
                1 => -_tiltAngle,
                2 => _tiltAngle,
                _ => 0f
            };
        }

        public void KillEntranceAndRestore()
        {
            if (_entranceSequence != null)
            {
                try
                {
                    if (_entranceSequence.IsActive())
                    {
                        _entranceSequence.Kill();
                    }
                }
                catch
                {
                    // Ignore during teardown
                }

                _entranceSequence = null;
            }

            RestoreCanonicalPoses();
        }

        public void RestoreCanonicalPoses()
        {
            if (!_isConfigured || _rocks == null)
            {
                return;
            }

            for (int index = 0; index < RockCount; index++)
            {
                Transform rock = _rocks[index];
                if (rock == null) continue;

                try
                {
                    rock.DOKill();
                }
                catch
                {
                    // Ignore during teardown
                }

                rock.localPosition = _canonicalLocalPositions[index];
                rock.localRotation = _canonicalLocalRotations[index];
                rock.localScale = _canonicalLocalScales[index];
            }
        }
    }
}
