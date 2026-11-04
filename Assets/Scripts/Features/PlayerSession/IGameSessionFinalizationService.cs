namespace BlockBlast.Features.PlayerSession
{
    /// <summary>
    /// Explicit run finalization gate.
    /// Defers session completion and cloud submission until Game Over decisions (revive vs. exit) are resolved.
    /// </summary>
    public interface IGameSessionFinalizationService
    {
        bool IsFinalized { get; }
        bool IsPendingFinalization { get; }
        bool TryFinalizeCurrentRun();
        void CancelPendingFinalization();
    }
}
