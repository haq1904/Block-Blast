namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Explicit service contract for binding and unbinding live gameplay services
    /// (Grid, Score, Spawn) to the persistent WorldManager.
    /// </summary>
    public interface IWorldGameplaySignalBindingService
    {
        bool TryBindFromServiceLocator(out string error);
        void UnbindGameplayServices();
    }
}
