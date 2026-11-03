using BlockBlast.Features.Lobby.GameCenter;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Minimal passive presentation UI router for Lobby scene surfaces.
    /// Manages visibility and exclusivity between Customization, Game Center, and Settings.
    /// Does not call ServiceLocator, mutate persistence, or make game flow decisions.
    /// </summary>
    public sealed class LobbyUiRouterView : MonoBehaviour
    {
        [Header("UI Surfaces")]
        [SerializeField] private LobbyWorldCustomizationOverlayView _customizationOverlay;
        [SerializeField] private LobbyGameCenterPanelView _gameCenterPanel;
        [SerializeField] private LobbySettingsOverlayView _settingsOverlay;

        public bool IsConfigured => _customizationOverlay != null && _gameCenterPanel != null && _settingsOverlay != null;

        public LobbyWorldCustomizationOverlayView CustomizationOverlay => _customizationOverlay;
        public LobbyGameCenterPanelView GameCenterPanel => _gameCenterPanel;
        public LobbySettingsOverlayView SettingsOverlay => _settingsOverlay;

        public void InitializeHidden()
        {
            if (_customizationOverlay != null) _customizationOverlay.SetImmediate(false);
            if (_gameCenterPanel != null) _gameCenterPanel.SetImmediate(false);
            if (_settingsOverlay != null) _settingsOverlay.SetImmediate(false);
        }

        public void ShowCustomization()
        {
            if (_gameCenterPanel != null) _gameCenterPanel.Hide();
            if (_settingsOverlay != null) _settingsOverlay.Hide();
            if (_customizationOverlay != null) _customizationOverlay.Show();
        }

        public void ShowGameCenter()
        {
            if (_customizationOverlay != null) _customizationOverlay.Hide();
            if (_settingsOverlay != null) _settingsOverlay.Hide();
            if (_gameCenterPanel != null) _gameCenterPanel.Show();
        }

        public void ShowSettings()
        {
            if (_customizationOverlay != null) _customizationOverlay.Hide();
            if (_gameCenterPanel != null) _gameCenterPanel.Hide();
            if (_settingsOverlay != null) _settingsOverlay.Show();
        }

        public void HideAll()
        {
            if (_customizationOverlay != null) _customizationOverlay.Hide();
            if (_gameCenterPanel != null) _gameCenterPanel.Hide();
            if (_settingsOverlay != null) _settingsOverlay.Hide();
        }

        public bool ValidateConfiguration(bool logFailure = true)
        {
            if (_customizationOverlay == null)
            {
                if (logFailure) Debug.LogError("[LobbyUiRouterView] _customizationOverlay reference is missing.", this);
                return false;
            }

            if (_gameCenterPanel == null)
            {
                if (logFailure) Debug.LogError("[LobbyUiRouterView] _gameCenterPanel reference is missing.", this);
                return false;
            }

            if (_settingsOverlay == null)
            {
                if (logFailure) Debug.LogError("[LobbyUiRouterView] _settingsOverlay reference is missing.", this);
                return false;
            }

            if (_customizationOverlay.gameObject.scene != gameObject.scene)
            {
                if (logFailure) Debug.LogError($"[LobbyUiRouterView] _customizationOverlay belongs to '{_customizationOverlay.gameObject.scene.name}', expected '{gameObject.scene.name}'.", this);
                return false;
            }

            if (_gameCenterPanel.gameObject.scene != gameObject.scene)
            {
                if (logFailure) Debug.LogError($"[LobbyUiRouterView] _gameCenterPanel belongs to '{_gameCenterPanel.gameObject.scene.name}', expected '{gameObject.scene.name}'.", this);
                return false;
            }

            if (_settingsOverlay.gameObject.scene != gameObject.scene)
            {
                if (logFailure) Debug.LogError($"[LobbyUiRouterView] _settingsOverlay belongs to '{_settingsOverlay.gameObject.scene.name}', expected '{gameObject.scene.name}'.", this);
                return false;
            }

            return true;
        }

        public void SetReferencesForTest(
            LobbyWorldCustomizationOverlayView customizationOverlay,
            LobbyGameCenterPanelView gameCenterPanel,
            LobbySettingsOverlayView settingsOverlay)
        {
            _customizationOverlay = customizationOverlay;
            _gameCenterPanel = gameCenterPanel;
            _settingsOverlay = settingsOverlay;
        }
    }
}
