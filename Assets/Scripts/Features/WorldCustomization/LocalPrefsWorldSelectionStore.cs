using BlockBlast.Core.Persistence;

namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Local PlayerPrefs-backed world selection store so the player's last chosen world
    /// persists across game restarts in local storage without requiring Cloud Code changes.
    /// </summary>
    public sealed class LocalPrefsWorldSelectionStore : IWorldSelectionStore
    {
        public const string DefaultStorageKey = "world_customization.last_selected_world_id";

        private readonly IKeyValueStore _store;
        private readonly string _storageKey;

        public LocalPrefsWorldSelectionStore(IKeyValueStore store = null, string storageKey = DefaultStorageKey)
        {
            _store = store ?? new PlayerPrefsKeyValueStore();
            _storageKey = string.IsNullOrWhiteSpace(storageKey) ? DefaultStorageKey : storageKey;
        }

        public bool HasSavedSelection =>
            _store.HasKey(_storageKey) && !string.IsNullOrWhiteSpace(_store.GetString(_storageKey, null));

        public string GetSelectedWorldId(string defaultWorldId)
        {
            if (!HasSavedSelection)
            {
                return defaultWorldId;
            }

            string saved = _store.GetString(_storageKey, defaultWorldId);
            return string.IsNullOrWhiteSpace(saved) ? defaultWorldId : saved.Trim();
        }

        public void SaveSelectedWorldId(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId))
            {
                return;
            }

            _store.SetString(_storageKey, worldId.Trim());
            _store.Save();
        }

        public void Clear()
        {
            if (_store.HasKey(_storageKey))
            {
                _store.DeleteKey(_storageKey);
                _store.Save();
            }
        }
    }
}
