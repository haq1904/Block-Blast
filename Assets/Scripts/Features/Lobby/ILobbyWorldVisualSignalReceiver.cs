using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Passive presentation receiver in world content scene that handles press feedback
    /// and exit animation in response to typed visual signals from Lobby.
    /// </summary>
    public interface ILobbyWorldVisualSignalReceiver
    {
        bool IsReady { get; }
        void PlayPressFeedback(LobbyWorldButtonAction action);
        Task PlayExitFeedbackAsync(CancellationToken cancellationToken = default);
        void ResetImmediate();
    }
}
