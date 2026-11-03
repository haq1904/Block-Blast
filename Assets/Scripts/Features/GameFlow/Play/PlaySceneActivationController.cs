using UnityEngine;

namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// Explicit route activation host for PlayScene gameplay systems.
    /// Does not auto-activate on scene load; awaits explicit route activation gate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlaySceneActivationController : MonoBehaviour, IPlayRouteActivationService
    {
        [Tooltip("Root GameObject containing PlayScene gameplay systems.")]
        [SerializeField] private GameObject _gameplaySystems;

        private bool _isRegistered;

        public bool IsGameplayActive { get; private set; }

        public GameObject GameplaySystems
        {
            get => _gameplaySystems;
            set => _gameplaySystems = value;
        }

        private void OnEnable()
        {
            if (ServiceLocator.TryGet<IPlayRouteActivationService>(out var existing) && existing != null && !ReferenceEquals(existing, this))
            {
                Debug.LogWarning("[PlaySceneActivationController] An active IPlayRouteActivationService is already registered. Disabling duplicate controller.", this);
                enabled = false;
                return;
            }

            ServiceLocator.Register<IPlayRouteActivationService>(this);
            _isRegistered = true;
        }

        private void OnDisable()
        {
            if (_isRegistered)
            {
                ServiceLocator.Unregister<IPlayRouteActivationService>(this);
                _isRegistered = false;
            }
        }

        private void OnDestroy()
        {
            if (_isRegistered)
            {
                ServiceLocator.Unregister<IPlayRouteActivationService>(this);
                _isRegistered = false;
            }
        }

        public void ActivateGameplaySystems()
        {
            if (IsGameplayActive)
            {
                return;
            }

            if (!ValidateConfiguration())
            {
                return;
            }

            _gameplaySystems.SetActive(true);
            IsGameplayActive = true;
        }

        private bool ValidateConfiguration()
        {
            if (_gameplaySystems == null)
            {
                Debug.LogError("[PlaySceneActivationController] Gameplay systems must be assigned.", this);
                return false;
            }

            if (_gameplaySystems.scene != gameObject.scene)
            {
                Debug.LogError("[PlaySceneActivationController] Gameplay systems must be in PlayScene.", this);
                return false;
            }

            return true;
        }
    }
}
