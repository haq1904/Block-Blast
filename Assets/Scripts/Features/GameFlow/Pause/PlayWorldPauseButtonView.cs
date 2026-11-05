using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Thin View forwarding 3D pointer clicks from collider to PausePanelController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayWorldPauseButtonView : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("The interaction collider used for raycasting.")]
        [SerializeField] private Collider _hitCollider;

        private bool _interactable = true;
        private bool _loggedMissingColliderError;

        public event Action Clicked;

        public Collider HitCollider
        {
            get => _hitCollider;
            set => _hitCollider = value;
        }

        public bool IsInteractable
        {
            get
            {
                if (_hitCollider == null)
                {
                    _hitCollider = GetComponent<Collider>();
                }
                return _interactable && _hitCollider != null && _hitCollider.enabled && _hitCollider.gameObject == gameObject;
            }
        }

        private void Awake()
        {
            EnsureCollider();
        }

        public bool EnsureCollider()
        {
            if (_hitCollider == null)
            {
                _hitCollider = GetComponent<Collider>();
            }

            if (_hitCollider == null)
            {
                if (!_loggedMissingColliderError)
                {
                    _loggedMissingColliderError = true;
                    Debug.LogError($"[PlayWorldPauseButtonView] Missing Collider on {name}. Button is disabled.", this);
                }
                return false;
            }

            if (_hitCollider.gameObject != gameObject)
            {
                if (!_loggedMissingColliderError)
                {
                    _loggedMissingColliderError = true;
                    Debug.LogError($"[PlayWorldPauseButtonView] Collider on {name} belongs to another GameObject ({_hitCollider.gameObject.name}). Button is disabled.", this);
                }
                return false;
            }

            return true;
        }

        public void SetInteractable(bool interactable)
        {
            _interactable = interactable;
            if (_hitCollider == null)
            {
                _hitCollider = GetComponent<Collider>();
            }

            if (_hitCollider != null && _hitCollider.gameObject == gameObject)
            {
                _hitCollider.enabled = interactable;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!EnsureCollider())
            {
                return;
            }

            if (!IsInteractable || (Application.isPlaying && !isActiveAndEnabled))
            {
                return;
            }

            if (eventData != null && eventData.dragging)
            {
                return;
            }

            if (ServiceLocator.TryGet<ISoundFXService>(out var sfx) && sfx != null)
            {
                sfx.PlaySound(SoundFXType.Click);
            }

            Clicked?.Invoke();
        }
    }
}
