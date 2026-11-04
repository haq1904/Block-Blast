namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Explicit commands sent by scene controllers to request game flow state transitions.
    /// </summary>
    public enum GameFlowIntent
    {
        InitializeIntro,
        InitializeLobby,
        InitializePlay,
        CompleteIntro,
        StartPlay,
        Pause,
        Resume,
        ReportGameOver,
        ReviveSucceeded,
        RestartPlay,
        ReturnHome
    }
}
