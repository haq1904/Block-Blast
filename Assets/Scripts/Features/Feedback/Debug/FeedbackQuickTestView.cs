using System;
using System.Collections.Generic;
using BlockBlast.Features.UI.Animation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Feedback.DebugTools
{
    /// <summary>
    /// Passive presentation view for the in-game Feedback Quick Test floating drawer.
    /// Holds serialized UI references and forwards input events without resolving services.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackQuickTestView : MonoBehaviour
    {
        [Header("Floating Toggle")]
        [SerializeField] private Button _openButton;

        [Header("Drawer")]
        [SerializeField] private GameObject _drawerRoot;
        [SerializeField] private UIPanelTransitionView _drawerTransition;
        [SerializeField] private Button _closeButton;

        [Header("Profile List")]
        [SerializeField] private RectTransform _profileListRoot;
        [SerializeField] private FeedbackQuickTestProfileButtonView _profileButtonTemplate;

        [Header("Position Presets")]
        [SerializeField] private Button _leftPositionButton;
        [SerializeField] private Button _centerPositionButton;
        [SerializeField] private Button _rightPositionButton;
        [SerializeField] private Color _presetNormalColor = new Color(0.95f, 0.93f, 0.89f, 1f);
        [SerializeField] private Color _presetSelectedColor = new Color(0.62f, 0.87f, 0.69f, 1f);

        [Header("Options & Actions")]
        [SerializeField] private Toggle _tapToPlayToggle;
        [SerializeField] private Toggle _ignoreCooldownToggle;
        [SerializeField] private Button _triggerButton;

        [Header("Status")]
        [SerializeField] private TMP_Text _statusText;

        private readonly List<FeedbackQuickTestProfileButtonView> _spawnedButtons =
            new List<FeedbackQuickTestProfileButtonView>();

        public event Action OpenRequested;
        public event Action CloseRequested;
        public event Action<int> ProfileSelected;
        public event Action<FeedbackQuickTestPositionPreset> PositionPresetSelected;
        public event Action<bool> TapToPlayChanged;
        public event Action<bool> IgnoreCooldownChanged;
        public event Action TriggerRequested;

        public bool IsDrawerOpen => _drawerRoot != null && _drawerRoot.activeSelf;

        private void Awake()
        {
            if (_profileButtonTemplate != null)
            {
                _profileButtonTemplate.gameObject.SetActive(false);
            }

            if (_statusText != null && _statusText.raycastTarget)
            {
                _statusText.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            if (_openButton != null) _openButton.onClick.AddListener(HandleOpenClicked);
            if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
            if (_leftPositionButton != null) _leftPositionButton.onClick.AddListener(HandleLeftClicked);
            if (_centerPositionButton != null) _centerPositionButton.onClick.AddListener(HandleCenterClicked);
            if (_rightPositionButton != null) _rightPositionButton.onClick.AddListener(HandleRightClicked);
            if (_tapToPlayToggle != null) _tapToPlayToggle.onValueChanged.AddListener(HandleTapToPlayToggled);
            if (_ignoreCooldownToggle != null) _ignoreCooldownToggle.onValueChanged.AddListener(HandleIgnoreCooldownToggled);
            if (_triggerButton != null) _triggerButton.onClick.AddListener(HandleTriggerClicked);
        }

        private void OnDisable()
        {
            if (_openButton != null) _openButton.onClick.RemoveListener(HandleOpenClicked);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
            if (_leftPositionButton != null) _leftPositionButton.onClick.RemoveListener(HandleLeftClicked);
            if (_centerPositionButton != null) _centerPositionButton.onClick.RemoveListener(HandleCenterClicked);
            if (_rightPositionButton != null) _rightPositionButton.onClick.RemoveListener(HandleRightClicked);
            if (_tapToPlayToggle != null) _tapToPlayToggle.onValueChanged.RemoveListener(HandleTapToPlayToggled);
            if (_ignoreCooldownToggle != null) _ignoreCooldownToggle.onValueChanged.RemoveListener(HandleIgnoreCooldownToggled);
            if (_triggerButton != null) _triggerButton.onClick.RemoveListener(HandleTriggerClicked);
        }

        private void OnDestroy()
        {
            ClearProfileButtons();
        }

        public void SetDrawerOpen(bool open, bool immediate = false)
        {
            if (_drawerTransition != null)
            {
                if (immediate)
                {
                    _drawerTransition.SetImmediate(open);
                }
                else if (open)
                {
                    _drawerTransition.Show();
                }
                else
                {
                    _drawerTransition.Hide();
                }
            }
            else if (_drawerRoot != null)
            {
                _drawerRoot.SetActive(open);
            }

            if (_openButton != null)
            {
                _openButton.gameObject.SetActive(!open);
            }
        }

        public void RenderProfiles(IReadOnlyList<FeedbackQuickTestEntry> entries, int selectedIndex)
        {
            ClearProfileButtons();

            if (entries == null || _profileListRoot == null || _profileButtonTemplate == null)
            {
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var item = Instantiate(_profileButtonTemplate, _profileListRoot);
                item.gameObject.name = $"Btn_Profile_{i}";
                item.gameObject.SetActive(true);
                item.Bind(i, entries[i] != null ? entries[i].DisplayName : "Missing", i == selectedIndex);
                item.Clicked += HandleProfileButtonClicked;
                _spawnedButtons.Add(item);
            }
        }

        public void UpdateSelection(int selectedIndex)
        {
            for (int i = 0; i < _spawnedButtons.Count; i++)
            {
                if (_spawnedButtons[i] != null)
                {
                    _spawnedButtons[i].SetSelected(i == selectedIndex);
                }
            }
        }

        public void RenderOptions(FeedbackQuickTestPositionPreset preset, bool tapToPlay, bool ignoreCooldown)
        {
            ApplyButtonTint(_leftPositionButton, preset == FeedbackQuickTestPositionPreset.Left);
            ApplyButtonTint(_centerPositionButton, preset == FeedbackQuickTestPositionPreset.Center);
            ApplyButtonTint(_rightPositionButton, preset == FeedbackQuickTestPositionPreset.Right);

            if (_tapToPlayToggle != null && _tapToPlayToggle.isOn != tapToPlay)
            {
                _tapToPlayToggle.SetIsOnWithoutNotify(tapToPlay);
            }

            if (_ignoreCooldownToggle != null && _ignoreCooldownToggle.isOn != ignoreCooldown)
            {
                _ignoreCooldownToggle.SetIsOnWithoutNotify(ignoreCooldown);
            }
        }

        public void RenderStatus(FeedbackQuickTestStatus status)
        {
            if (_statusText == null)
            {
                return;
            }

            string shakeState = !status.HasCameraShakeService
                ? "N/A"
                : !status.ShakeEnabled
                    ? "OFF"
                    : status.ShakeSupported
                        ? "ON"
                        : "NOHW";

            string hapticState = !status.HasHapticService
                ? "N/A"
                : !status.HapticEnabled
                    ? "OFF"
                    : status.HapticSupported
                        ? "ON"
                        : "PC/NOHW";

            _statusText.text = $"Shake: {shakeState} | Haptic: {hapticState}\n{status.LastActionSummary}";
        }

        private void ClearProfileButtons()
        {
            for (int i = 0; i < _spawnedButtons.Count; i++)
            {
                var btn = _spawnedButtons[i];
                if (btn != null)
                {
                    btn.Clicked -= HandleProfileButtonClicked;
                    Destroy(btn.gameObject);
                }
            }
            _spawnedButtons.Clear();
        }

        private void ApplyButtonTint(Button button, bool selected)
        {
            if (button != null && button.targetGraphic != null)
            {
                button.targetGraphic.color = selected ? _presetSelectedColor : _presetNormalColor;
            }
        }

        private void HandleOpenClicked() => OpenRequested?.Invoke();
        private void HandleCloseClicked() => CloseRequested?.Invoke();
        private void HandleProfileButtonClicked(int index) => ProfileSelected?.Invoke(index);
        private void HandleLeftClicked() => PositionPresetSelected?.Invoke(FeedbackQuickTestPositionPreset.Left);
        private void HandleCenterClicked() => PositionPresetSelected?.Invoke(FeedbackQuickTestPositionPreset.Center);
        private void HandleRightClicked() => PositionPresetSelected?.Invoke(FeedbackQuickTestPositionPreset.Right);
        private void HandleTapToPlayToggled(bool value) => TapToPlayChanged?.Invoke(value);
        private void HandleIgnoreCooldownToggled(bool value) => IgnoreCooldownChanged?.Invoke(value);
        private void HandleTriggerClicked() => TriggerRequested?.Invoke();
    }
}
