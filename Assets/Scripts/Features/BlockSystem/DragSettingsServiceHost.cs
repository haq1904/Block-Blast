using BlockBlast.Core.Persistence;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlockBlast.Features.BlockSystem
{
    /// <summary>
    /// Persistent lifecycle host mounted on SceneServices that initializes, registers,
    /// and flushes <see cref="IDragSettingsService"/> across Lobby and Play transitions.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class DragSettingsServiceHost : MonoBehaviour
    {
        private DragSettingsService _service;
        private bool _isRegistered;

        public IDragSettingsService Service => _service;

        private void Awake()
        {
            if (ServiceLocator.TryGet<IDragSettingsService>(out var existing) &&
                existing != null &&
                !ReferenceEquals(existing, _service))
            {
                Debug.LogWarning("[DragSettingsServiceHost] Duplicate IDragSettingsService found. Destroying component.", this);
                if (Application.isPlaying)
                {
                    Destroy(this);
                }
                else
                {
                    DestroyImmediate(this);
                }
                return;
            }

            _service = new DragSettingsService(new PlayerPrefsKeyValueStore());
            _service.LoadAndApply();
            _service.DragSensitivityChanged += HandleDragSensitivityChanged;
            ApplyPixelDragThreshold(_service.DragSensitivity);
            ServiceLocator.Register<IDragSettingsService>(_service);
            _isRegistered = true;
        }

        private void Start()
        {
            if (_service != null)
            {
                ApplyPixelDragThreshold(_service.DragSensitivity);
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                _service?.Flush();
            }
        }

        private void OnApplicationQuit()
        {
            _service?.Flush();
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.DragSensitivityChanged -= HandleDragSensitivityChanged;
                _service.Flush();
            }

            if (_isRegistered && _service != null)
            {
                ServiceLocator.Unregister<IDragSettingsService>(_service);
                _isRegistered = false;
            }
        }

        private void HandleDragSensitivityChanged(float sensitivity)
        {
            ApplyPixelDragThreshold(sensitivity);
        }

        private void ApplyPixelDragThreshold(float sensitivity)
        {
            EventSystem eventSystem = EventSystem.current != null
                ? EventSystem.current
                : GetComponentInChildren<EventSystem>(true);

            if (eventSystem != null)
            {
                eventSystem.pixelDragThreshold = DragSettingsService.ComputePixelDragThreshold(sensitivity);
            }
        }
    }
}
