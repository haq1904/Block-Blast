using System;
using System.Collections.Generic;
using BlockBlast.Features.GameFlow.Play;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.ScoreSystem;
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
        [SerializeField] private LobbyWorldVisualSignalReceiver _visualReceiver;
        [SerializeField] private WorldPlayTransitionVfxController _fogController;
        [SerializeField] private WorldScoreView _scoreView;

        private readonly List<IWorldGameplayReactor> _playReactors = new List<IWorldGameplayReactor>();

        public string WorldId => _worldId;
        public WorldContentPresentation CurrentPresentation { get; private set; } = WorldContentPresentation.None;
        public GameObject WorldObjects => _worldObjects;
        public GameObject LobbyObjects => _lobbyObjects;
        public GameObject PlayObjects => _playObjects;

        public LobbyWorldVisualSignalReceiver VisualReceiver
        {
            get => _visualReceiver;
            set => _visualReceiver = value;
        }

        public WorldPlayTransitionVfxController FogController
        {
            get
            {
                if (_fogController == null) RefreshCachedComponents();
                return _fogController;
            }
            set => _fogController = value;
        }

        public ILobbyWorldVisualSignalReceiver LobbyVisualReceiver
        {
            get
            {
                if (_visualReceiver == null) RefreshCachedComponents();
                return _visualReceiver;
            }
        }

        public IWorldScorePresentation ScorePresentation
        {
            get
            {
                if (_scoreView == null) RefreshCachedComponents();
                return _scoreView;
            }
        }

        public WorldScoreView ScoreView
        {
            get => _scoreView;
            set => _scoreView = value;
        }

        public IReadOnlyList<IWorldGameplayReactor> PlayReactors
        {
            get
            {
                if (_playReactors.Count == 0) RefreshCachedComponents();
                return _playReactors;
            }
        }

        private void Awake()
        {
            SetPresentation(WorldContentPresentation.None);
            RefreshCachedComponents();
        }

        private void OnEnable()
        {
            RefreshCachedComponents();
        }

        public void ConfigureForTest(
            string worldId,
            GameObject worldObjects,
            GameObject lobbyObjects,
            GameObject playObjects,
            LobbyWorldVisualSignalReceiver visualReceiver = null,
            WorldPlayTransitionVfxController fogController = null,
            WorldScoreView scoreView = null)
        {
            _worldId = worldId;
            _worldObjects = worldObjects;
            _lobbyObjects = lobbyObjects;
            _playObjects = playObjects;
            _visualReceiver = visualReceiver;
            _fogController = fogController;
            _scoreView = scoreView;
            RefreshCachedComponents();
        }

        public void RefreshCachedComponents()
        {
            if (this == null)
            {
                return;
            }

            _playReactors.Clear();
            if (_playObjects != null)
            {
                var reactors = _playObjects.GetComponentsInChildren<IWorldGameplayReactor>(true);
                if (reactors != null)
                {
                    _playReactors.AddRange(reactors);
                }
            }
            if (_worldObjects != null)
            {
                var reactors = _worldObjects.GetComponentsInChildren<IWorldGameplayReactor>(true);
                if (reactors != null)
                {
                    _playReactors.AddRange(reactors);
                }
            }

            if (_visualReceiver == null && _lobbyObjects != null)
            {
                _visualReceiver = _lobbyObjects.GetComponentInChildren<LobbyWorldVisualSignalReceiver>(true);
            }

            if (_fogController == null && _worldObjects != null)
            {
                _fogController = _worldObjects.GetComponentInChildren<WorldPlayTransitionVfxController>(true);
            }

            if (_scoreView == null && _playObjects != null)
            {
                _scoreView = _playObjects.GetComponentInChildren<WorldScoreView>(true);
            }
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

            if (presentation == WorldContentPresentation.WorldAndLobby)
            {
                if (_visualReceiver == null || _fogController == null)
                {
                    RefreshCachedComponents();
                }

                if (_visualReceiver == null)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldContentSceneRoot missing LobbyWorldVisualSignalReceiver for WorldAndLobby presentation.";
                    return false;
                }

                if (_fogController == null)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldContentSceneRoot missing WorldPlayTransitionVfxController under WorldObjects.";
                    return false;
                }

                SetPresentation(presentation);

                if (!_visualReceiver.IsReady)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "LobbyWorldVisualSignalReceiver failed to become ready for WorldAndLobby presentation.";
                    return false;
                }

                if (!_fogController.IsReady)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldPlayTransitionVfxController failed to become ready for WorldAndLobby presentation.";
                    return false;
                }

                error = null;
                return true;
            }

            if (presentation == WorldContentPresentation.WorldAndPlay)
            {
                if (_scoreView == null)
                {
                    RefreshCachedComponents();
                }

                if (_scoreView == null)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldContentSceneRoot missing WorldScoreView for WorldAndPlay presentation.";
                    return false;
                }

                if (_playObjects != null && !_scoreView.transform.IsChildOf(_playObjects.transform))
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldContentSceneRoot WorldScoreView must be a child of PlayObjects.";
                    return false;
                }

                if (!_scoreView.IsReady)
                {
                    SetPresentation(WorldContentPresentation.None);
                    error = "WorldContentSceneRoot WorldScoreView failed readiness check.";
                    return false;
                }

                SetPresentation(presentation);
                error = null;
                return true;
            }

            SetPresentation(presentation);
            error = null;
            return true;
        }

        public void SetPresentation(WorldContentPresentation presentation)
        {
            if (this == null)
            {
                return;
            }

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
                    if (_worldObjects != null) _worldObjects.SetActive(false);
                    if (_lobbyObjects != null) _lobbyObjects.SetActive(false);
                    if (_playObjects != null) _playObjects.SetActive(false);
                    break;
            }
        }
    }
}
