using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Contract implemented by Lobby to prepare audio/camera/fog visuals before route transition to Play,
    /// and to restore visual state if transition fails.
    /// </summary>
    public interface ILobbyPlayTransitionParticipant
    {
        Task PrepareForPlayAsync(CancellationToken serviceLifetime);
        Task RestoreLobbyAfterFailureAsync(CancellationToken serviceLifetime);
    }
}
