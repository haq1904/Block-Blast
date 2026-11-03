using System.Collections.Generic;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.ScoreSystem;

namespace BlockBlast.Features.WorldCustomization
{
    public enum WorldContentPresentation
    {
        None = 0,
        WorldAndLobby = 1,
        WorldAndPlay = 2
    }

    public interface IWorldContentScene
    {
        string WorldId { get; }
        WorldContentPresentation CurrentPresentation { get; }
        IReadOnlyList<IWorldGameplayReactor> PlayReactors { get; }
        ILobbyWorldVisualSignalReceiver LobbyVisualReceiver { get; }
        IWorldScorePresentation ScorePresentation { get; }
        bool TrySetPresentation(WorldContentPresentation presentation, out string error);
    }
}
