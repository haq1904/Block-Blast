using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.PlayerCloud;
using BlockBlast.Features.PlayerData;
using BlockBlast.Features.WorldCustomization.Cloud;
using UnityEngine;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    public sealed partial class LobbyWorldCustomizationDataController
    {
        private const string DevUnlockPrefsKey = "world_customization.dev_unlock_all";
#if UNITY_EDITOR
        private static bool? s_editorDevUnlockBypassEnabled;

        public static event Action<bool> EditorDevUnlockBypassChanged;

        public static bool EditorDevUnlockBypassEnabled
        {
            get
            {
                if (!s_editorDevUnlockBypassEnabled.HasValue)
                {
                    s_editorDevUnlockBypassEnabled = PlayerPrefs.GetInt(DevUnlockPrefsKey, 0) == 1;
                }
                return s_editorDevUnlockBypassEnabled.Value;
            }
        }

        public static void SetEditorDevUnlockBypass(bool enabled)
        {
            bool changed = !s_editorDevUnlockBypassEnabled.HasValue || s_editorDevUnlockBypassEnabled.Value != enabled;
            s_editorDevUnlockBypassEnabled = enabled;
            PlayerPrefs.SetInt(DevUnlockPrefsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();

            if (changed)
            {
                EditorDevUnlockBypassChanged?.Invoke(enabled);
            }
        }

        public bool IsDevUnlockBypassEnabled => EditorDevUnlockBypassEnabled;

        public void SetDevUnlockBypassEnabled(bool enabled)
        {
            SetEditorDevUnlockBypass(enabled);
            if (_isOverlayOpen)
            {
                RenderCurrent();
            }
        }

        private void HandleEditorDevUnlockBypassChanged(bool _)
        {
            if (_isOverlayOpen)
            {
                RenderCurrent();
            }
        }
#endif

        private bool GetIsDevUnlockBypassEnabled()
        {
#if UNITY_EDITOR
            return EditorDevUnlockBypassEnabled;
#else
            return false;
#endif
        }

        private bool IsUndeployedZeroRequirementWorld(string worldId, WorldCustomizationCloudState cloudState)
        {
            if (string.IsNullOrWhiteSpace(worldId) || _catalog == null || !_catalog.TryGetWorld(worldId, out var def) || def == null)
            {
                return false;
            }

            if (GetIsDevUnlockBypassEnabled())
            {
                return true;
            }

            bool isDefault = string.Equals(_catalog.DefaultWorldId, def.Id, StringComparison.Ordinal) ||
                             string.Equals(def.Id, "default", StringComparison.Ordinal);
            bool hasReqs = def.Requirements != null && def.Requirements.Count > 0;
            if (!isDefault && hasReqs)
            {
                return false;
            }

            if (cloudState == null || !cloudState.HasAuthoritativeSnapshot || cloudState.Snapshot == null)
            {
                return true;
            }

            return !cloudState.Snapshot.TryGetWorld(worldId, out _);
        }

        private bool ShouldPreserveLocalSelection(string worldId, WorldCustomizationCloudState cloudState)
        {
            if (string.IsNullOrWhiteSpace(worldId) || _catalog == null || !_catalog.TryGetWorld(worldId, out var def) || def == null)
            {
                return false;
            }

            if (GetIsDevUnlockBypassEnabled())
            {
                return true;
            }

            bool isDefault = string.Equals(_catalog.DefaultWorldId, def.Id, StringComparison.Ordinal) ||
                             string.Equals(def.Id, "default", StringComparison.Ordinal);

            if (!isDefault && IsUndeployedZeroRequirementWorld(worldId, cloudState))
            {
                return true;
            }

            if (_worldService == null || !_worldService.HasPersistedSelection)
            {
                return false;
            }

            bool hasReqs = def.Requirements != null && def.Requirements.Count > 0;
            if (isDefault || !hasReqs)
            {
                return true;
            }

            return cloudState != null &&
                   cloudState.HasAuthoritativeSnapshot &&
                   cloudState.Snapshot != null &&
                   cloudState.Snapshot.TryGetWorld(worldId, out var item) &&
                   item != null &&
                   item.IsUnlocked;
        }

        public void ReconcileSelectionOnActivation()
        {
            if (_cloudService == null || _selectionApplier == null || _catalog == null) return;

            var state = _cloudService.State;
            string currentLocalId = _worldService != null ? _worldService.SelectedWorldId : null;
            if (ShouldPreserveLocalSelection(currentLocalId, state))
            {
                return;
            }

            if (state.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(state.Snapshot.SelectedWorldId))
            {
                string targetId = state.Snapshot.SelectedWorldId;
                if (_catalog.TryGetWorld(targetId, out _))
                {
                    var ct = _lifecycleCts != null ? _lifecycleCts.Token : CancellationToken.None;
                    _ = ApplyReconciledSelectionAsync(targetId, ct);
                }
            }
        }

        private async Task ApplyReconciledSelectionAsync(string targetWorldId, CancellationToken ct)
        {
            try
            {
                bool applied = await _selectionApplier.ApplySelectionAsync(targetWorldId, ct);
                if (applied && !ct.IsCancellationRequested && _isOverlayOpen)
                {
                    RenderCurrent();
                }
            }
            catch (OperationCanceledException)
            {
                // Lifecycle cancelled during scene unload.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyWorldCustomizationDataController] Background world reconciliation failed: {ex.Message}");
            }
        }

        private PlayerStats ResolveCachedLifetimeStats()
        {
            if (_playerCloudService == null && ServiceLocator.TryGet<IPlayerCloudService>(out var playerCloudService))
            {
                _playerCloudService = playerCloudService;
            }

            return _playerCloudService != null ? _playerCloudService.CachedSnapshot?.LifetimeStats : null;
        }

        private string GetEffectiveSelectedWorldId()
        {
            var state = _cloudService != null ? _cloudService.State : null;
            string localId = _worldService != null ? _worldService.SelectedWorldId : null;

            if (ShouldPreserveLocalSelection(localId, state))
            {
                return localId;
            }

            if (state != null && state.HasAuthoritativeSnapshot && !string.IsNullOrEmpty(state.Snapshot.SelectedWorldId))
            {
                return state.Snapshot.SelectedWorldId;
            }

            if (!string.IsNullOrEmpty(localId))
            {
                return localId;
            }

            return _catalog != null ? _catalog.DefaultWorldId : "default";
        }

        private void SyncIndexToActiveWorld()
        {
            if (_catalog == null || _catalog.Worlds == null || _catalog.Worlds.Count == 0) return;

            string activeId = GetEffectiveSelectedWorldId();

            if (!string.IsNullOrEmpty(activeId))
            {
                for (int i = 0; i < _catalog.Worlds.Count; i++)
                {
                    if (_catalog.Worlds[i] != null &&
                        string.Equals(_catalog.Worlds[i].Id, activeId, StringComparison.Ordinal))
                    {
                        _currentCarouselIndex = i;
                        return;
                    }
                }
            }

            _currentCarouselIndex = 0;
        }
    }
}
