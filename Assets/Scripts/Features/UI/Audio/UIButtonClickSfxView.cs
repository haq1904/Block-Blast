using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockBlast.Features.UI.Audio
{
    /// <summary>
    /// Passive audio presentation component attached to UnityEngine.UI.Button roots.
    /// Plays exactly one randomized click SFX through ISoundFXService on valid, non-dragging pointer clicks.
    /// </summary>
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public sealed class UIButtonClickSfxView : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Button _button;

        public Button TargetButton
        {
            get => _button;
            set => _button = value;
        }

        private void Awake()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }
        }

        private void Reset()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_button == null || !_button.IsInteractable() || (eventData != null && eventData.dragging))
            {
                return;
            }

            if (ServiceLocator.TryGet<ISoundFXService>(out var sfx) && sfx != null)
            {
                sfx.PlaySound(SoundFXType.Click);
            }
        }
    }
}
