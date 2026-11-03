namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// Service contract for explicit activation of PlayScene gameplay systems upon route arrival.
    /// </summary>
    public interface IPlayRouteActivationService
    {
        bool IsGameplayActive { get; }
        void ActivateGameplaySystems();
    }
}
