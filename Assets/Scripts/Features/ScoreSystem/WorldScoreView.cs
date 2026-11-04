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

        private Vector3 _originalScoreScale = Vector3.one;
        private Vector3 _originalScoreLocalPos = Vector3.zero;
        private bool _hasOriginalTransform;
        private int _displayedScore;
        private Sequence _activeSequence;

        public bool IsReady => _scoreText != null && _bestScoreText != null;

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
            DisableRaycastTarget();
        }

        private void OnEnable()
        {
            CacheOriginalTransform();
            ResetVisualState();
        }

        private void OnDisable()
        {
            ResetVisualState();
        }

        private void OnDestroy()
        {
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
