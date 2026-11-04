using UnityEngine;
using UnityEngine.Serialization;

namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Passive presentation receiver placed in the world content scene under PlayObjects.
    /// Connects to presentation signal sources (currently IPlayWorldPauseVisualSignalSource via ServiceLocator)
    /// and dispatches feedback to feature-specific presentation views (e.g. PlayWorldPauseFeedbackView).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayWorldVisualReceiver : MonoBehaviour, IPlayWorldPauseVisualSignalReceiver
    {
        [Tooltip("Passive feedback view handling DOTween squash/rebound on the pause button prop.")]
        [FormerlySerializedAs("_feedbackView")]
        [SerializeField] private PlayWorldPauseFeedbackView _pauseFeedbackView;

        private IPlayWorldPauseVisualSignalSource _registeredSource;

        public PlayWorldPauseFeedbackView PauseFeedbackView
        {
            get => _pauseFeedbackView;
            set => _pauseFeedbackView = value;
        }

        public bool IsRegistered => _registeredSource != null;
        public bool IsReady => _pauseFeedbackView != null && _registeredSource != null;

        private void OnEnable()
        {
            TryRegisterFromServiceLocator();
        }

        private void Start()
        {
            if (_registeredSource == null)
            {
                TryRegisterFromServiceLocator();
            }
        }

        private void OnDisable()
        {
            UnregisterFromSource();
            ResetImmediate();
        }

        private void OnDestroy()
        {
            UnregisterFromSource();
            ResetImmediate();
        }

        public void TryRegisterFromServiceLocator()
        {
            if (_registeredSource == null && ServiceLocator.TryGet<IPlayWorldPauseVisualSignalSource>(out var source))
            {
                TryRegisterWithSource(source);
            }
        }

        public bool TryRegisterWithSource(IPlayWorldPauseVisualSignalSource source)
        {
            if (source == null)
            {
                return false;
            }

            if (ReferenceEquals(_registeredSource, source))
            {
                return true;
            }

            if (_registeredSource != null)
            {
                _registeredSource.UnregisterVisualReceiver(this);
                _registeredSource = null;
            }

            if (source.TryRegisterVisualReceiver(this))
            {
                _registeredSource = source;
                return true;
            }

            return false;
        }

        public void UnregisterFromSource()
        {
            if (_registeredSource != null)
            {
                _registeredSource.UnregisterVisualReceiver(this);
                _registeredSource = null;
            }
        }

        public void PlayPressFeedback()
        {
            if (_pauseFeedbackView != null)
            {
                _pauseFeedbackView.PlayPressFeedback();
            }
        }

        public void ResetImmediate()
        {
            if (_pauseFeedbackView != null)
            {
                _pauseFeedbackView.ResetImmediate();
            }
        }
    }
}
