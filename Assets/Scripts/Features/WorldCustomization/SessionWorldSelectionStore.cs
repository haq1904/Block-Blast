namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Process/session in-memory world selection store.
    /// Prevents cross-account local persistence; cloud snapshot cache + selection applier owns cross-session selection.
    /// </summary>
    public sealed class SessionWorldSelectionStore : IWorldSelectionStore
    {
        private string _selectedWorldId;

        public SessionWorldSelectionStore(string initialWorldId = null)
        {
            _selectedWorldId = initialWorldId;
        }

        public bool HasSavedSelection => !string.IsNullOrEmpty(_selectedWorldId);

        public string GetSelectedWorldId(string defaultWorldId)
        {
            return string.IsNullOrEmpty(_selectedWorldId) ? defaultWorldId : _selectedWorldId;
        }

        public void SaveSelectedWorldId(string worldId)
        {
            if (!string.IsNullOrEmpty(worldId))
            {
                _selectedWorldId = worldId;
            }
        }
    }
}
