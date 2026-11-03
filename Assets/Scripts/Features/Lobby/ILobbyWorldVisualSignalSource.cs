namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Visual signal source owned by Lobby that accepts late registration from a single active
    /// world-content visual receiver.
    /// </summary>
    public interface ILobbyWorldVisualSignalSource
    {
        bool TryRegisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver);
        void UnregisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver);
    }
}
