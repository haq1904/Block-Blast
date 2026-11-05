using DG.Tweening;
using TMPro;
using UnityEngine;

namespace BlockBlast.Features.ScoreSystem
{
    /// <summary>
    /// World-owned passive presentation view for score display.
    /// Does not resolve services or listen to game events directly;
    /// all updates are pushed explicitly via IWorldScorePresentation.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldScoreView : MonoBehaviour, IWorldScorePresentation
    {
        [Header("Text Display")]
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _bestScoreText;

        [Header("Score Count & Juice Settings")]
        [Tooltip("Peak scale bonus applied as the rolling score reaches target (e.g. 0.2 = 1.2x scale).")]
        [SerializeField] private float _scoreScaleBonus = 0.2f;

        [Tooltip("Micro-vibration shake amplitude while score rolls up.")]
        [SerializeField] private float _scoreShakeStrength = 3.5f;

        [Tooltip("Minimum rolling score duration in seconds.")]
        [SerializeField] private float _minCountDuration = 0.25f;

        [Tooltip("Maximum rolling score duration in seconds.")]
        [SerializeField] private float _maxCountDuration = 0.65f;

        [Tooltip("Duration of elastic spring settling back to original scale.")]
        [SerializeField] private float _settleDuration = 0.18f;

        [Header("Trophy Glow & Shine Settings")]
        [Tooltip("The Renderer of the trophy object at the best score panel.")]
        [SerializeField] private Renderer _trophyRenderer;

        [Tooltip("Toggle periodic trophy shine on or off.")]
        [SerializeField] private bool _enableTrophyShine = true;

        [Tooltip("Interval in seconds between periodic shine pulses.")]
        [SerializeField] private float _trophyShineInterval = 4.5f;

        [Tooltip("Total duration of one shine pulse (rise + fall).")]
        [SerializeField] private float _trophyShineDuration = 0.42f;

        [Tooltip("Peak HDR emission color for the shine pulse.")]
        [ColorUsage(showAlpha: false, hdr: true)]
        [SerializeField] private Color _trophyShineColor = new Color(2.0f, 1.6f, 0.5f);

        [Tooltip("Peak scale multiplier during the shine pulse (1.0 = no scale change).")]
        [SerializeField] private float _trophyScalePunch = 1.07f;

        [Tooltip("Initial delay before the first periodic shine pulse starts.")]
        [SerializeField] private float _trophyInitialDelay = 1.2f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static MaterialPropertyBlock s_trophyMpb;
        private static MaterialPropertyBlock TrophyMpb => s_trophyMpb ??= new MaterialPropertyBlock();

        private Sequence _trophyLoopSequence;
        private Vector3 _originalTrophyScale = Vector3.one;
        private bool _hasOriginalTrophyScale;

        private Vector3 _originalScoreScale = Vector3.one;
        private Vector3 _originalScoreLocalPos = Vector3.zero;
        private bool _hasOriginalTransform;
        private int _displayedScore;
        private Sequence _activeSequence;

        public bool IsReady => _scoreText != null && _bestScoreText != null;

        public Renderer TrophyRenderer
        {
            get => _trophyRenderer;
            set
            {
                StopTrophyShine();
                _trophyRenderer = value;
                _hasOriginalTrophyScale = false;
                CacheOriginalTrophyScale();
                if (isActiveAndEnabled && _enableTrophyShine)
                {
                    StartTrophyShine();
                }
            }
        }

        public TMP_Text ScoreText
        {
            get => _scoreText;
            set
            {
                _scoreText = value;
                _hasOriginalTransform = false;
                CacheOriginalTransform();
                DisableRaycastTarget();
            }
        }

        public TMP_Text BestScoreText
        {
            get => _bestScoreText;
            set
            {
                _bestScoreText = value;
                DisableRaycastTarget();
            }
        }

        private void Awake()
        {
            CacheOriginalTransform();
            CacheOriginalTrophyScale();
            DisableRaycastTarget();
        }

        private void OnEnable()
        {
            CacheOriginalTransform();
            ResetVisualState();
            CacheOriginalTrophyScale();
            if (_enableTrophyShine)
            {
                StartTrophyShine();
            }
        }

        private void OnDisable()
        {
            StopTrophyShine();
            ResetVisualState();
        }

        private void OnDestroy()
        {
            StopTrophyShine();
            KillActiveTween();
        }

        public void SetRunStartSnapshot(int currentScore, int runStartHighScore)
        {
            ResetVisualState();
            _displayedScore = currentScore;
            if (_scoreText != null)
            {
                _scoreText.text = currentScore.ToString();
            }
            if (_bestScoreText != null)
            {
                _bestScoreText.text = runStartHighScore.ToString();
            }
        }

        public void SetScoreImmediate(int currentScore)
        {
            ResetVisualState();
            _displayedScore = currentScore;
            if (_scoreText != null)
            {
                _scoreText.text = currentScore.ToString();
            }
        }

        public void PlayScoreChanged(int currentScore, int gainedPoints)
        {
            if (_scoreText == null)
            {
                return;
            }

            if (gainedPoints <= 0)
            {
                SetScoreImmediate(currentScore);
                return;
            }

            KillActiveTween();

            int targetScore = currentScore;
            float countDuration = Mathf.Clamp(gainedPoints * 0.04f, _minCountDuration, _maxCountDuration);

            Sequence scoreSeq = DOTween.Sequence();
            scoreSeq.SetTarget(_scoreText.transform);
            scoreSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            scoreSeq.Join(DOTween.To(() => _displayedScore, x =>
            {
                _displayedScore = x;
                if (_scoreText != null)
                {
                    _scoreText.text = _displayedScore.ToString();
                }
            }, targetScore, countDuration).SetEase(Ease.OutQuad));

            scoreSeq.Join(_scoreText.transform.DOScale(_originalScoreScale * (1f + _scoreScaleBonus), countDuration).SetEase(Ease.InQuad));
            scoreSeq.Join(_scoreText.transform.DOShakePosition(countDuration, _scoreShakeStrength, vibrato: 20, randomness: 90f, snapping: false, fadeOut: false));

            scoreSeq.AppendCallback(() =>
            {
                _displayedScore = targetScore;
                if (_scoreText != null)
                {
                    _scoreText.text = targetScore.ToString();
                    _scoreText.transform.localPosition = _originalScoreLocalPos;
                }
            });

            scoreSeq.Append(_scoreText.transform.DOScale(_originalScoreScale, _settleDuration).SetEase(Ease.OutBack));

            _activeSequence = scoreSeq;
        }

        public void ResetVisualState()
        {
            KillActiveTween();
            if (_scoreText != null && _hasOriginalTransform)
            {
                _scoreText.transform.localPosition = _originalScoreLocalPos;
                _scoreText.transform.localScale = _originalScoreScale;
            }
        }

        private void CacheOriginalTransform()
        {
            if (_scoreText != null && !_hasOriginalTransform)
            {
                _originalScoreScale = _scoreText.transform.localScale;
                _originalScoreLocalPos = _scoreText.transform.localPosition;
                _hasOriginalTransform = true;
            }
        }

        private void DisableRaycastTarget()
        {
            if (_scoreText != null && _scoreText.raycastTarget)
            {
                _scoreText.raycastTarget = false;
            }

            if (_bestScoreText != null && _bestScoreText.raycastTarget)
            {
                _bestScoreText.raycastTarget = false;
            }
        }

        public void StartTrophyShine()
        {
            StopTrophyShine();
            if (_trophyRenderer == null || !_enableTrophyShine) return;

            CacheOriginalTrophyScale();

            Sequence loopSeq = DOTween.Sequence();
            loopSeq.SetTarget(gameObject);
            loopSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (_trophyInitialDelay > 0f)
            {
                loopSeq.AppendInterval(_trophyInitialDelay);
            }

            loopSeq.AppendCallback(PlaySingleTrophyShine);
            loopSeq.AppendInterval(Mathf.Max(0.1f, _trophyShineInterval));
            loopSeq.SetLoops(-1);

            _trophyLoopSequence = loopSeq;
        }

        public void StopTrophyShine()
        {
            if (_trophyLoopSequence != null && _trophyLoopSequence.IsActive())
            {
                _trophyLoopSequence.Kill();
                _trophyLoopSequence = null;
            }

            ResetTrophyVisuals();
        }

        public void PlaySingleTrophyShine()
        {
            if (_trophyRenderer == null) return;

            CacheOriginalTrophyScale();
            Transform trophyTransform = _trophyRenderer.transform;
            trophyTransform.DOKill();

            float riseDuration = _trophyShineDuration * 0.35f;
            float fallDuration = _trophyShineDuration * 0.65f;
            Vector3 punchScale = _originalTrophyScale * _trophyScalePunch;

            Sequence pulseSeq = DOTween.Sequence();
            pulseSeq.SetTarget(trophyTransform.gameObject);
            pulseSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            // Emission Rise
            pulseSeq.Append(DOTween.To(() => Color.black, c => ApplyTrophyEmission(c), _trophyShineColor, riseDuration)
                .SetEase(Ease.OutQuad));
            // Scale Pop Rise
            pulseSeq.Join(trophyTransform.DOScale(punchScale, riseDuration).SetEase(Ease.OutQuad));

            // Emission Decisive Fall
            pulseSeq.Append(DOTween.To(() => _trophyShineColor, c => ApplyTrophyEmission(c), Color.black, fallDuration)
                .SetEase(Ease.OutQuart));
            // Scale Snap-back
            pulseSeq.Join(trophyTransform.DOScale(_originalTrophyScale, fallDuration).SetEase(Ease.OutQuad));

            pulseSeq.OnComplete(() =>
            {
                ResetTrophyVisuals();
            });
        }

        private void ApplyTrophyEmission(Color color)
        {
            if (_trophyRenderer == null) return;
            TrophyMpb.Clear();
            _trophyRenderer.GetPropertyBlock(TrophyMpb);
            TrophyMpb.SetColor(EmissionColorId, color);
            _trophyRenderer.SetPropertyBlock(TrophyMpb);
        }

        private void ResetTrophyVisuals()
        {
            if (_trophyRenderer != null)
            {
                _trophyRenderer.transform.DOKill();
                if (_hasOriginalTrophyScale)
                {
                    _trophyRenderer.transform.localScale = _originalTrophyScale;
                }
                _trophyRenderer.SetPropertyBlock(null);
            }
        }

        private void CacheOriginalTrophyScale()
        {
            if (_trophyRenderer != null && !_hasOriginalTrophyScale)
            {
                _originalTrophyScale = _trophyRenderer.transform.localScale;
                _hasOriginalTrophyScale = true;
            }
        }

        private void KillActiveTween()
        {
            if (_activeSequence != null && _activeSequence.IsActive())
            {
                _activeSequence.Kill();
                _activeSequence = null;
            }

            if (_scoreText != null)
            {
                _scoreText.transform.DOKill();
            }
        }
    }
}
