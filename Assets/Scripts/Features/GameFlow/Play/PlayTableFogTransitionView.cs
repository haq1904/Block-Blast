using System;
using System.Threading;
using System.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;

namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// Passive presentation View controlling two fog curtains moving in from the left and right
    /// to cover and reveal the 8x8 play table.
    /// </summary>
    public sealed class PlayTableFogTransitionView : MonoBehaviour
    {
        [Header("Transforms")]
        [Tooltip("Root transform of the left fog curtain.")]
        [SerializeField] private Transform _leftFogRoot;

        [Tooltip("Root transform of the right fog curtain.")]
        [SerializeField] private Transform _rightFogRoot;

        [Tooltip("Optional center anchor for table world position.")]
        [SerializeField] private Transform _tableCenterAnchor;

        [Header("Particle Systems")]
        [Tooltip("Particle system for the left fog curtain.")]
        [SerializeField] private ParticleSystem _leftParticles;

        [Tooltip("Particle system for the right fog curtain.")]
        [SerializeField] private ParticleSystem _rightParticles;

        [Header("Dimensions")]
        [Tooltip("Width of the 8x8 gameplay grid.")]
        [SerializeField, Min(1f)] private float _gridWidth = 8f;

        [Tooltip("Depth of the 8x8 gameplay grid.")]
        [SerializeField, Min(1f)] private float _gridDepth = 8f;

        [Tooltip("Side spawn offset outside grid edges in units.")]
        [SerializeField, Range(2f, 10f)] private float _sideSpawnOffset = 2.5f;

        [Tooltip("Center offset when covered, allowing a slight overlap in the middle.")]
        [SerializeField, Min(0f)] private float _coveredCenterOffset = 2f;

        [Header("Timing")]
        [Tooltip("Duration in seconds for the fog to cover the table.")]
        [SerializeField, Min(0.01f)] private float _coverDuration = 0.75f;

        [FormerlySerializedAs("_holdAfterPlaySceneActive")]
        [Tooltip("Hold duration in seconds before revealing.")]
        [SerializeField, Min(0f)] private float _holdBeforeReveal = 0.45f;

        [Tooltip("Duration in seconds for the fog to reveal the table.")]
        [SerializeField, Min(0.01f)] private float _revealDuration = 0.9f;

        [Header("Easing")]
        [Tooltip("Ease function for covering animation.")]
        [SerializeField] private Ease _coverEase = Ease.InOutSine;

        [Tooltip("Ease function for revealing animation.")]
        [SerializeField] private Ease _revealEase = Ease.InOutSine;

        private Sequence _coverSequence;
        private Sequence _revealSequence;
        private TaskCompletionSource<bool> _coverTcs;
        private TaskCompletionSource<bool> _revealTcs;
        private bool _isCovered;

        public Transform LeftFogRoot
        {
            get => _leftFogRoot;
            set => _leftFogRoot = value;
        }

        public Transform RightFogRoot
        {
            get => _rightFogRoot;
            set => _rightFogRoot = value;
        }

        public Transform TableCenterAnchor
        {
            get => _tableCenterAnchor;
            set => _tableCenterAnchor = value;
        }

        public ParticleSystem LeftParticles
        {
            get => _leftParticles;
            set => _leftParticles = value;
        }

        public ParticleSystem RightParticles
        {
            get => _rightParticles;
            set => _rightParticles = value;
        }

        public float GridWidth
        {
            get => _gridWidth;
            set => _gridWidth = Mathf.Max(1f, value);
        }

        public float GridDepth
        {
            get => _gridDepth;
            set => _gridDepth = Mathf.Max(1f, value);
        }

        public float SideSpawnOffset
        {
            get => _sideSpawnOffset;
            set => _sideSpawnOffset = Mathf.Clamp(value, 2f, 10f);
        }

        public float CoveredCenterOffset
        {
            get => _coveredCenterOffset;
            set => _coveredCenterOffset = Mathf.Max(0f, value);
        }

        public float CoverDuration
        {
            get => _coverDuration;
            set => _coverDuration = Mathf.Max(0.01f, value);
        }

        public float HoldBeforeReveal
        {
            get => _holdBeforeReveal;
            set => _holdBeforeReveal = Mathf.Max(0f, value);
        }

        public float HoldAfterPlaySceneActive
        {
            get => _holdBeforeReveal;
            set => _holdBeforeReveal = Mathf.Max(0f, value);
        }

        public float RevealDuration
        {
            get => _revealDuration;
            set => _revealDuration = Mathf.Max(0.01f, value);
        }

        public bool IsCovered => _isCovered;

        public float HalfWidth => _gridWidth * 0.5f;
        public float StartDistance => HalfWidth + _sideSpawnOffset;
        public Vector3 LeftStartPosition => new Vector3(-StartDistance, 0f, 0f);
        public Vector3 RightStartPosition => new Vector3(StartDistance, 0f, 0f);
        public Vector3 LeftCoverPosition => new Vector3(-_coveredCenterOffset, 0f, 0f);
        public Vector3 RightCoverPosition => new Vector3(_coveredCenterOffset, 0f, 0f);

        private static readonly Vector3 InitialScale = new Vector3(0.92f, 0.92f, 0.92f);

        private void Awake()
        {
            ResetImmediate();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
#endif
            ResetImmediate();
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
#endif
            ResetImmediate();
        }

        /// <summary>
        /// Plays the cover animation, moving both fog curtains from the sides toward the table center.
        /// Resolves when the table is fully covered.
        /// </summary>
        public Task PlayCoverAsync(CancellationToken cancellationToken = default)
        {
            KillSequences();
            _isCovered = false;

            if (cancellationToken.IsCancellationRequested)
            {
                ResetImmediate();
                return Task.FromCanceled(cancellationToken);
            }

            // Prepare transforms
            if (_leftFogRoot != null)
            {
                _leftFogRoot.localPosition = LeftStartPosition;
                _leftFogRoot.localScale = InitialScale;
            }

            if (_rightFogRoot != null)
            {
                _rightFogRoot.localPosition = RightStartPosition;
                _rightFogRoot.localScale = InitialScale;
            }

            // Start particles
            if (_leftParticles != null)
            {
                RestartParticles(_leftParticles);
            }

            if (_rightParticles != null)
            {
                RestartParticles(_rightParticles);
            }

            if (_leftFogRoot == null && _rightFogRoot == null)
            {
                _isCovered = true;
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _coverTcs = tcs;
            bool completed = false;

            Sequence localSeq = DOTween.Sequence();
            _coverSequence = localSeq;
            localSeq.SetTarget(gameObject);
            localSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (_leftFogRoot != null)
            {
                localSeq.Append(_leftFogRoot.DOLocalMove(LeftCoverPosition, _coverDuration).SetEase(_coverEase));
                localSeq.Join(_leftFogRoot.DOScale(Vector3.one, _coverDuration).SetEase(_coverEase));
            }

            if (_rightFogRoot != null)
            {
                localSeq.Join(_rightFogRoot.DOLocalMove(RightCoverPosition, _coverDuration).SetEase(_coverEase));
                localSeq.Join(_rightFogRoot.DOScale(Vector3.one, _coverDuration).SetEase(_coverEase));
            }

            CancellationTokenRegistration registration = default;

            void Cleanup()
            {
                registration.Dispose();
                if (ReferenceEquals(_coverSequence, localSeq))
                {
                    _coverSequence = null;
                }

                if (ReferenceEquals(_coverTcs, tcs))
                {
                    _coverTcs = null;
                }
            }

            localSeq.OnComplete(() =>
            {
                completed = true;
                _isCovered = true;
                Cleanup();
                ApplyCanonicalCoveredTransforms();
                tcs.TrySetResult(true);
            });

            localSeq.OnKill(() =>
            {
                if (!completed)
                {
                    Cleanup();
                    RestoreCanonicalVisualState();
                    if (cancellationToken.IsCancellationRequested)
                    {
                        tcs.TrySetCanceled(cancellationToken);
                    }
                    else
                    {
                        tcs.TrySetCanceled();
                    }
                }
            });

            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    if (!completed && localSeq != null && localSeq.IsActive())
                    {
                        localSeq.Kill();
                    }
                });
            }

            return tcs.Task;
        }

        /// <summary>
        /// Plays the reveal sequence: waits for configured hold duration, stops emission,
        /// and pulls both curtains back to their starting positions.
        /// Resolves when reveal animation completes.
        /// </summary>
        public Task PlayRevealAsync(CancellationToken cancellationToken = default)
        {
            KillRevealSequence();

            if (cancellationToken.IsCancellationRequested)
            {
                ResetImmediate();
                return Task.FromCanceled(cancellationToken);
            }

            if (_leftFogRoot == null && _rightFogRoot == null && _holdBeforeReveal <= 0f)
            {
                _isCovered = false;
                StopAndClearParticles();
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _revealTcs = tcs;
            bool completed = false;

            Sequence localSeq = DOTween.Sequence();
            _revealSequence = localSeq;
            localSeq.SetTarget(gameObject);
            localSeq.SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (_holdBeforeReveal > 0f)
            {
                localSeq.AppendInterval(_holdBeforeReveal);
            }

            localSeq.AppendCallback(() =>
            {
                if (_leftParticles != null)
                {
                    _leftParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                if (_rightParticles != null)
                {
                    _rightParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            });

            if (_leftFogRoot != null)
            {
                localSeq.Append(_leftFogRoot.DOLocalMove(LeftStartPosition, _revealDuration).SetEase(_revealEase));
                localSeq.Join(_leftFogRoot.DOScale(InitialScale, _revealDuration).SetEase(_revealEase));
            }

            if (_rightFogRoot != null)
            {
                localSeq.Join(_rightFogRoot.DOLocalMove(RightStartPosition, _revealDuration).SetEase(_revealEase));
                localSeq.Join(_rightFogRoot.DOScale(InitialScale, _revealDuration).SetEase(_revealEase));
            }

            CancellationTokenRegistration registration = default;

            void Cleanup()
            {
                registration.Dispose();
                if (ReferenceEquals(_revealSequence, localSeq))
                {
                    _revealSequence = null;
                }

                if (ReferenceEquals(_revealTcs, tcs))
                {
                    _revealTcs = null;
                }
            }

            localSeq.OnComplete(() =>
            {
                completed = true;
                _isCovered = false;
                Cleanup();
                StopAndClearParticles();
                ApplyCanonicalRevealedTransforms();
                tcs.TrySetResult(true);
            });

            localSeq.OnKill(() =>
            {
                if (!completed)
                {
                    Cleanup();
                    RestoreCanonicalVisualState();
                    if (cancellationToken.IsCancellationRequested)
                    {
                        tcs.TrySetCanceled(cancellationToken);
                    }
                    else
                    {
                        tcs.TrySetCanceled();
                    }
                }
            });

            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    if (!completed && localSeq != null && localSeq.IsActive())
                    {
                        localSeq.Kill();
                    }
                });
            }

            return tcs.Task;
        }

        /// <summary>
        /// Compatibility entry point for unawaited fire-and-forget reveal.
        /// </summary>
        public void PlayRevealAfterActivation()
        {
            _ = PlayRevealAsync(CancellationToken.None);
        }

        /// <summary>
        /// Immediately stops all sequences and particle emissions, restoring canonical starting poses.
        /// </summary>
        public void ResetImmediate()
        {
            KillSequences();
            _isCovered = false;
            RestoreCanonicalVisualState();
        }

        private void StopAndClearParticles()
        {
            if (_leftParticles != null)
            {
                _leftParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_rightParticles != null)
            {
                _rightParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void ApplyCanonicalRevealedTransforms()
        {
            if (_leftFogRoot != null)
            {
                _leftFogRoot.localPosition = LeftStartPosition;
                _leftFogRoot.localScale = InitialScale;
            }

            if (_rightFogRoot != null)
            {
                _rightFogRoot.localPosition = RightStartPosition;
                _rightFogRoot.localScale = InitialScale;
            }
        }

        private void ApplyCanonicalCoveredTransforms()
        {
            if (_leftFogRoot != null)
            {
                _leftFogRoot.localPosition = LeftCoverPosition;
                _leftFogRoot.localScale = Vector3.one;
            }

            if (_rightFogRoot != null)
            {
                _rightFogRoot.localPosition = RightCoverPosition;
                _rightFogRoot.localScale = Vector3.one;
            }
        }

        private void RestoreCanonicalVisualState()
        {
            StopAndClearParticles();

            if (_leftFogRoot != null)
            {
                _leftFogRoot.localPosition = LeftStartPosition;
                _leftFogRoot.localScale = InitialScale;
            }

            if (_rightFogRoot != null)
            {
                _rightFogRoot.localPosition = RightStartPosition;
                _rightFogRoot.localScale = InitialScale;
            }
        }

        private void KillSequences()
        {
            KillCoverSequence();
            KillRevealSequence();
        }

        private static void RestartParticles(ParticleSystem particles)
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Play(true);
        }

        private void KillCoverSequence()
        {
            if (_coverSequence != null)
            {
                Sequence seq = _coverSequence;
                _coverSequence = null;
                try
                {
                    if (seq.IsActive())
                    {
                        seq.Kill();
                    }
                }
                catch
                {
                    // Ignore during teardown
                }
            }

            if (_coverTcs != null)
            {
                var tcs = _coverTcs;
                _coverTcs = null;
                tcs.TrySetCanceled();
            }
        }

        private void KillRevealSequence()
        {
            if (_revealSequence != null)
            {
                Sequence seq = _revealSequence;
                _revealSequence = null;
                try
                {
                    if (seq.IsActive())
                    {
                        seq.Kill();
                    }
                }
                catch
                {
                    // Ignore during teardown
                }
            }

            if (_revealTcs != null)
            {
                var tcs = _revealTcs;
                _revealTcs = null;
                tcs.TrySetCanceled();
            }
        }
    }
}
