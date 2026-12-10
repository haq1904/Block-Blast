namespace BlockBlast.Features.WorldCustomization
{
    public interface IWorldSelectionStore
    {
        bool HasSavedSelection { get; }
        string GetSelectedWorldId(string defaultWorldId);
        void SaveSelectedWorldId(string worldId);
    }
}
