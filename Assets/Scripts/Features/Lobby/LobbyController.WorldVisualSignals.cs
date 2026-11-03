using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    public sealed partial class LobbyController : ILobbyWorldVisualSignalSource
    {
        private ILobbyWorldVisualSignalReceiver _activeVisualReceiver;

        public ILobbyWorldVisualSignalReceiver ActiveVisualReceiver => _activeVisualReceiver;

        public bool TryRegisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver)
        {
            if (receiver == null)
            {
                return false;
            }

            if (ReferenceEquals(_activeVisualReceiver, receiver))
            {
                return true;
            }

            if (_activeVisualReceiver != null)
            {
                Debug.LogWarning("[LobbyController] Cannot register visual receiver: another receiver is already active.", this);
                return false;
            }

            _activeVisualReceiver = receiver;
            return true;
        }

        public void UnregisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver)
        {
            if (ReferenceEquals(_activeVisualReceiver, receiver))
            {
                _activeVisualReceiver = null;
            }
        }

        private void PublishPressFeedback(LobbyWorldButtonAction action)
        {
            if (_activeVisualReceiver != null)
            {
                _activeVisualReceiver.PlayPressFeedback(action);
            }
        }

        private async Task PublishExitFeedbackAsync(CancellationToken cancellationToken = default)
        {
            if (_activeVisualReceiver != null)
            {
                await _activeVisualReceiver.PlayExitFeedbackAsync(cancellationToken);
            }
            else
            {
                Debug.LogWarning("[LobbyController] No active visual receiver available for play exit animation.", this);
            }
        }

        private void ResetVisualReceiverImmediate()
        {
            if (_activeVisualReceiver != null)
            {
                _activeVisualReceiver.ResetImmediate();
            }
        }
    }
}
