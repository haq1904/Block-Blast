using System;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization
{
    [DisallowMultipleComponent]
    public sealed class WorldContentSceneRoot : MonoBehaviour, IWorldContentScene
    {
        [SerializeField] private string _worldId = "default";
        [SerializeField] private GameObject _worldObjects;
        [SerializeField] private GameObject _lobbyObjects;
        [SerializeField] private GameObject _playObjects;
        [SerializeField] private WorldVisualManager _visualManager;

        public string WorldId => _worldId;
        public WorldContentPresentation CurrentPresentation { get; private set; } = WorldContentPresentation.None;
        public GameObject WorldObjects => _worldObjects;
        public GameObject LobbyObjects => _lobbyObjects;
        public GameObject PlayObjects => _playObjects;

        public IWorldVisualManager VisualManager
        {
            get
            {
                if (_visualManager == null)
                {
                    _visualManager = GetComponentInChildren<WorldVisualManager>(true);
                }
                return _visualManager;
            }
            set => _visualManager = value as WorldVisualManager;
        }

        public void ConfigureForTest(
            string worldId,
            GameObject worldObjects,
            GameObject lobbyObjects,
            GameObject playObjects,
            WorldVisualManager visualManager = null)
        {
            _worldId = worldId;
            _worldObjects = worldObjects;
            _lobbyObjects = lobbyObjects;
            _playObjects = playObjects;
            _visualManager = visualManager;
        }

        private void Awake()
        {
            SetPresentation(WorldContentPresentation.None);
        }

        public bool TrySetPresentation(WorldContentPresentation presentation, out string error)
        {
            if (this == null)
            {
                error = "World content root was destroyed.";
                return false;
            }

            if (_worldObjects == null || _lobbyObjects == null || _playObjects == null)
            {
                error = "WorldContentSceneRoot has null group references.";
                return false;
            }

            var vm = VisualManager;
            if (vm == null)
            {
                SetPresentation(WorldContentPresentation.None);
                error = "WorldContentSceneRoot missing IWorldVisualManager.";
                return false;
            }

            // Activate presentation game objects first so child components become active and register/enable
            SetPresentation(presentation);

            if (!vm.TrySetPresentation(presentation, out error))
            {
                SetPresentation(WorldContentPresentation.None);
                return false;
            }

            error = null;
            return true;
        }

        public void SetPresentation(WorldContentPresentation presentation)
        {
            if (this == null) return;

            CurrentPresentation = presentation;

            switch (presentation)
            {
                case WorldContentPresentation.WorldAndLobby:
                    if (_worldObjects != null) _worldObjects.SetActive(true);
                    if (_lobbyObjects != null) _lobbyObjects.SetActive(true);
                    if (_playObjects != null) _playObjects.SetActive(false);
                    break;

                case WorldContentPresentation.WorldAndPlay:
                    if (_worldObjects != null) _worldObjects.SetActive(true);
                    if (_lobbyObjects != null) _lobbyObjects.SetActive(false);
                    if (_playObjects != null) _playObjects.SetActive(true);
                    break;

                case WorldContentPresentation.None:
                default:
                    VisualManager?.ResetPresentation();
                    if (_worldObjects != null) _worldObjects.SetActive(false);
                    if (_lobbyObjects != null) _lobbyObjects.SetActive(false);
                    if (_playObjects != null) _playObjects.SetActive(false);
                    break;
            }
        }
    }
}
