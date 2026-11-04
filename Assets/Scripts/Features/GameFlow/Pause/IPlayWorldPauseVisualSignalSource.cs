namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Visual signal source owned by PausePanelController that accepts late registration from a single active
    /// world-content visual receiver.
    /// </summary>
    public interface IPlayWorldPauseVisualSignalSource
    {
        bool TryRegisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver);
        void UnregisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver);
    }
}
