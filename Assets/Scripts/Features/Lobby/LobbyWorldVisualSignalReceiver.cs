using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Passive visual presentation receiver located in the world content scene (e.g. World_Default/LobbyObjects).
    /// Receives typed button visual signals from LobbyController and controls feedback and exit animations.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyWorldVisualSignalReceiver : MonoBehaviour, ILobbyWorldVisualSignalReceiver
    {
        [System.Serializable]
        public struct ActionFeedbackBinding
        {
            [Tooltip("Target button action.")]
            public LobbyWorldButtonAction Action;

            [Tooltip("Feedback view for this action in the world content scene.")]
            public LobbyWorldButtonFeedbackView FeedbackView;

            public ActionFeedbackBinding(LobbyWorldButtonAction action, LobbyWorldButtonFeedbackView feedbackView)
            {
                Action = action;
                FeedbackView = feedbackView;
            }
        }

        [Header("Bindings")]
        [Tooltip("Bindings mapping each world button action to its feedback view.")]
        [SerializeField] private ActionFeedbackBinding[] _bindings = new ActionFeedbackBinding[4];

        [Header("Exit Animation")]
        [Tooltip("Exit view that collapses button feedback views during play transition.")]
        [SerializeField] private LobbyWorldButtonsExitView _exitView;

        private ILobbyWorldVisualSignalSource _registeredSource;

        public ActionFeedbackBinding[] Bindings
        {
            get => _bindings;
            set => _bindings = value;
        }

        public LobbyWorldButtonsExitView ExitView
        {
            get => _exitView;
            set => _exitView = value;
        }

        public bool IsRegistered => _registeredSource != null;

        public bool IsReady => ValidateConfiguration(logErrors: false) && _registeredSource != null;

        private void OnEnable()
        {
            if (_registeredSource == null && ServiceLocator.TryGet<ILobbyWorldVisualSignalSource>(out var source))
            {
                TryRegisterWithSource(source);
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

        public bool TryRegisterWithSource(ILobbyWorldVisualSignalSource source)
        {
            if (source == null)
            {
                return false;
            }

            if (_registeredSource == source)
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

        public void PlayPressFeedback(LobbyWorldButtonAction action)
        {
            if (_bindings == null)
            {
                return;
            }

            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i].Action == action && _bindings[i].FeedbackView != null)
                {
                    _bindings[i].FeedbackView.PlayPressSequence();
                    return;
                }
            }
        }

        public Task PlayExitFeedbackAsync(CancellationToken cancellationToken = default)
        {
            if (_exitView != null)
            {
                return _exitView.PlayExitAsync(cancellationToken);
            }

            return Task.CompletedTask;
        }

        public void ResetImmediate()
        {
            if (_exitView != null)
            {
                _exitView.ResetImmediate();
            }

            if (_bindings != null)
            {
                for (int i = 0; i < _bindings.Length; i++)
                {
                    if (_bindings[i].FeedbackView != null)
                    {
                        _bindings[i].FeedbackView.StopFeedbackAndRestoreBaseState();
                    }
                }
            }
        }

        public bool ValidateConfiguration(bool logErrors = true)
        {
            if (_bindings == null || _bindings.Length != 4)
            {
                if (logErrors)
                {
                    Debug.LogError("[LobbyWorldVisualSignalReceiver] Must have exactly 4 action bindings.", this);
                }
                return false;
            }

            var seenActions = new HashSet<LobbyWorldButtonAction>();
            for (int i = 0; i < _bindings.Length; i++)
            {
                var binding = _bindings[i];
                if (binding.FeedbackView == null)
                {
                    if (logErrors)
                    {
                        Debug.LogError($"[LobbyWorldVisualSignalReceiver] FeedbackView is null for action '{binding.Action}' at index {i}.", this);
                    }
                    return false;
                }

                if (!seenActions.Add(binding.Action))
                {
                    if (logErrors)
                    {
                        Debug.LogError($"[LobbyWorldVisualSignalReceiver] Duplicate action binding '{binding.Action}' at index {i}.", this);
                    }
                    return false;
                }
            }

            if (!seenActions.Contains(LobbyWorldButtonAction.Play) ||
                !seenActions.Contains(LobbyWorldButtonAction.Customization) ||
                !seenActions.Contains(LobbyWorldButtonAction.GameCenter) ||
                !seenActions.Contains(LobbyWorldButtonAction.Settings))
            {
                if (logErrors)
                {
                    Debug.LogError("[LobbyWorldVisualSignalReceiver] Bindings must contain Play, Customization, GameCenter, and Settings.", this);
                }
                return false;
            }

            if (_exitView == null)
            {
                if (logErrors)
                {
                    Debug.LogError("[LobbyWorldVisualSignalReceiver] _exitView reference is missing.", this);
                }
                return false;
            }

            return true;
        }
    }
}
