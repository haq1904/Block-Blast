using UnityEngine;

namespace BlockBlast.Features.Feedback.DebugTools
{
    /// <summary>
    /// MonoBehaviour host connecting FeedbackQuickTestView to FeedbackQuickTestSession.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackQuickTestController : MonoBehaviour
    {
        [Tooltip("Catalog listing all FeedbackProfileSO presets available in the quick-test drawer.")]
        [SerializeField] private FeedbackQuickTestCatalogSO _catalog;

        [Tooltip("Passive UI view managing the floating FB button and drawer controls.")]
        [SerializeField] private FeedbackQuickTestView _view;

        private FeedbackQuickTestSession _session;

        public FeedbackQuickTestCatalogSO Catalog
        {
            get => _catalog;
            set => _catalog = value;
        }

        public FeedbackQuickTestView View
        {
            get => _view;
            set => _view = value;
        }

        public FeedbackQuickTestSession Session => _session;

        private void Awake()
        {
            if (_view == null)
            {
                _view = GetComponent<FeedbackQuickTestView>();
            }

            _session = new FeedbackQuickTestSession(_catalog);
        }

        private void Start()
        {
            if (_view == null)
            {
                return;
            }

            _view.RenderProfiles(_catalog != null ? _catalog.Entries : null, _session.SelectedIndex);
            _view.RenderOptions(_session.PositionPreset, _session.TapToPlay, _session.IgnoreCooldown);
            _view.SetDrawerOpen(false, immediate: true);
            _view.RenderStatus(_session.GetStatus());
        }

        private void OnEnable()
        {
            if (_view == null)
            {
                return;
            }

            _view.OpenRequested += HandleOpenRequested;
            _view.CloseRequested += HandleCloseRequested;
            _view.ProfileSelected += HandleProfileSelected;
            _view.PositionPresetSelected += HandlePositionPresetSelected;
            _view.TapToPlayChanged += HandleTapToPlayChanged;
            _view.IgnoreCooldownChanged += HandleIgnoreCooldownChanged;
            _view.TriggerRequested += HandleTriggerRequested;
        }

        private void OnDisable()
        {
            if (_view == null)
            {
                return;
            }

            _view.OpenRequested -= HandleOpenRequested;
            _view.CloseRequested -= HandleCloseRequested;
            _view.ProfileSelected -= HandleProfileSelected;
            _view.PositionPresetSelected -= HandlePositionPresetSelected;
            _view.TapToPlayChanged -= HandleTapToPlayChanged;
            _view.IgnoreCooldownChanged -= HandleIgnoreCooldownChanged;
            _view.TriggerRequested -= HandleTriggerRequested;
        }

        private void HandleOpenRequested()
        {
            _view.SetDrawerOpen(true);
            _view.RenderOptions(_session.PositionPreset, _session.TapToPlay, _session.IgnoreCooldown);
            _view.RenderStatus(_session.GetStatus());
        }

        private void HandleCloseRequested()
        {
            _view.SetDrawerOpen(false);
        }

        private void HandleProfileSelected(int index)
        {
            _session.SelectProfile(index);
            _view.UpdateSelection(_session.SelectedIndex);
            _view.RenderStatus(_session.GetStatus());
        }

        private void HandlePositionPresetSelected(FeedbackQuickTestPositionPreset preset)
        {
            _session.SetPositionPreset(preset);
            _view.RenderOptions(_session.PositionPreset, _session.TapToPlay, _session.IgnoreCooldown);
        }

        private void HandleTapToPlayChanged(bool enabled)
        {
            _session.SetTapToPlay(enabled);
            _view.RenderOptions(_session.PositionPreset, _session.TapToPlay, _session.IgnoreCooldown);
        }

        private void HandleIgnoreCooldownChanged(bool enabled)
        {
            _session.SetIgnoreCooldown(enabled);
            _view.RenderOptions(_session.PositionPreset, _session.TapToPlay, _session.IgnoreCooldown);
        }

        private void HandleTriggerRequested()
        {
            _session.TriggerSelected();
            _view.RenderStatus(_session.GetStatus());
        }
    }
}
