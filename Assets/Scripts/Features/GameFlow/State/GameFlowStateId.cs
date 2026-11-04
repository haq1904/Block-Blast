namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Identifiers for both stable and transitional states of the global game flow.
    /// </summary>
    public enum GameFlowStateId
    {
        // Stable states
        Bootstrapping,
        Intro,
        Lobby,
        Playing,
        Paused,
        GameOver,
        Faulted,

        // Transitional states
        LoadingLobby,
        EnteringPlay,
        RestartingPlay,
        ReturningToLobby,
        Recovering
    }
}
