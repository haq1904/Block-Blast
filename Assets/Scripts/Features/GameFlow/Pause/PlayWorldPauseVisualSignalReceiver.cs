using UnityEngine;

namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Passive presentation receiver placed in the world content scene under PlayObjects.
    /// Connects to IPlayWorldPauseVisualSignalSource via ServiceLocator and dispatches press feedback to PlayWorldPauseFeedbackView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayWorldPauseVisualSignalReceiver : MonoBehaviour, IPlayWorldPauseVisualSignalReceiver
    {
        [Tooltip("Passive feedback view handling DOTween squash/rebound on the pause button prop.")]
        [SerializeField] private PlayWorldPauseFeedbackView _feedbackView;

        private IPlayWorldPauseVisualSignalSource _registeredSource;

        public PlayWorldPauseFeedbackView FeedbackView
        {
            get => _feedbackView;
            set => _feedbackView = value;
        }

        public bool IsRegistered => _registeredSource != null;
        public bool IsReady => _feedbackView != null && _registeredSource != null;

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
            if (_feedbackView != null)
            {
                _feedbackView.PlayPressFeedback();
            }
        }

        public void ResetImmediate()
        {
            if (_feedbackView != null)
            {
                _feedbackView.ResetImmediate();
            }
        }
    }
}
