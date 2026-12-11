using System;
using System.Collections.Generic;
using BlockBlast.Features.GameFlow.Pause;
using BlockBlast.Features.GameFlow.Play;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.ScoreSystem;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Per-world visual coordinator managing score presentation, pause feedback,
    /// lobby readiness, and world-specific gameplay reactors.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldVisualManager : MonoBehaviour, IWorldVisualManager
    {
        [Tooltip("Lobby visual receiver managing lighting/button cues in Lobby presentation.")]
        [SerializeField] private LobbyWorldVisualSignalReceiver _visualReceiver;

        [Tooltip("Transition VFX controller handling fog/environment in Lobby presentation.")]
        [SerializeField] private WorldPlayTransitionVfxController _fogController;

        [Tooltip("Score presentation view displaying current score and run-start best score.")]
        [SerializeField] private WorldScoreView _scoreView;

        [Tooltip("Optional pause button visual receiver for resetting pause prop feedback.")]
        [SerializeField] private PlayWorldVisualReceiver _pauseVisualReceiver;

        [Tooltip("Optional visual reactors for world-specific gameplay VFX.")]
        [SerializeField] private MonoBehaviour[] _reactorComponents;

        private readonly List<IWorldGameplayReactor> _cachedReactors = new List<IWorldGameplayReactor>();
        private bool _isInitialized;

        public LobbyWorldVisualSignalReceiver VisualReceiver
        {
            get => _visualReceiver;
            set => _visualReceiver = value;
        }

        public WorldPlayTransitionVfxController FogController
        {
            get => _fogController;
            set => _fogController = value;
        }

        public WorldScoreView ScoreView
        {
            get => _scoreView;
            set => _scoreView = value;
        }

        public PlayWorldVisualReceiver PauseVisualReceiver
        {
            get => _pauseVisualReceiver;
            set => _pauseVisualReceiver = value;
        }

        public IReadOnlyList<IWorldGameplayReactor> CachedReactors
        {
            get
            {
                EnsureInitialized();
                return _cachedReactors;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
        }

        public void ConfigureForTest(
            LobbyWorldVisualSignalReceiver visualReceiver = null,
            WorldPlayTransitionVfxController fogController = null,
            WorldScoreView scoreView = null,
            PlayWorldVisualReceiver pauseVisualReceiver = null,
            IReadOnlyList<IWorldGameplayReactor> reactors = null)
        {
            _visualReceiver = visualReceiver;
            _fogController = fogController;
            _scoreView = scoreView;
            _pauseVisualReceiver = pauseVisualReceiver;
            _cachedReactors.Clear();
            if (reactors != null)
            {
                for (int i = 0; i < reactors.Count; i++)
                {
                    if (reactors[i] != null)
                    {
                        _cachedReactors.Add(reactors[i]);
                    }
                }
            }
            _isInitialized = true;
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;
            RefreshCachedComponents();
            _isInitialized = true;
        }

        public void RefreshCachedComponents()
        {
            _cachedReactors.Clear();
            if (_reactorComponents != null)
            {
                for (int i = 0; i < _reactorComponents.Length; i++)
                {
                    if (_reactorComponents[i] is IWorldGameplayReactor reactor)
                    {
                        _cachedReactors.Add(reactor);
                    }
                }
            }
        }

        public bool IsReadyFor(WorldContentPresentation presentation)
        {
            EnsureInitialized();
            switch (presentation)
            {
                case WorldContentPresentation.WorldAndLobby:
                    return _visualReceiver != null && _visualReceiver.IsReady
                        && _fogController != null && _fogController.IsReady;

                case WorldContentPresentation.WorldAndPlay:
                    return _scoreView != null && _scoreView.IsReady;

                case WorldContentPresentation.None:
                default:
                    return true;
            }
        }

        public bool TrySetPresentation(WorldContentPresentation presentation, out string error)
        {
            EnsureInitialized();
            if (!IsReadyFor(presentation))
            {
                switch (presentation)
                {
                    case WorldContentPresentation.WorldAndLobby:
                        if (_visualReceiver == null)
                        {
                            error = "WorldVisualManager missing LobbyWorldVisualSignalReceiver.";
                            return false;
                        }
                        if (_fogController == null)
                        {
                            error = "WorldVisualManager missing WorldPlayTransitionVfxController.";
                            return false;
                        }
                        if (!_visualReceiver.IsReady)
                        {
                            error = "WorldVisualManager LobbyWorldVisualSignalReceiver failed readiness.";
                            return false;
                        }
                        error = "WorldVisualManager WorldPlayTransitionVfxController failed readiness.";
                        return false;

                    case WorldContentPresentation.WorldAndPlay:
                        if (_scoreView == null)
                        {
                            error = "WorldVisualManager missing WorldScoreView.";
                            return false;
                        }
                        error = "WorldVisualManager WorldScoreView failed readiness.";
                        return false;

                    default:
                        break;
                }
            }

            error = null;
            return true;
        }

        public void ApplyScoreSnapshot(in WorldScoreSnapshot snapshot)
        {
            if (_scoreView != null)
            {
                _scoreView.SetRunStartSnapshot(snapshot.CurrentScore, snapshot.RunStartHighScore);
            }
        }

        public void PlayScoreChanged(in WorldScoreChangedContext context)
        {
            if (_scoreView != null)
            {
                _scoreView.PlayScoreChanged(context.CurrentScore, context.GainedPoints);
            }
        }

        public void PlayLineClear(in WorldLineClearContext context)
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayLineClear(context);
            }
        }

        public void PlayTableClear(in WorldTableClearContext context)
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayTableClear(context);
            }
        }

        public void PlayComboChanged(in WorldComboContext context)
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayComboChanged(context);
            }
        }

        public void PlayStressStateChanged(in WorldStressContext context)
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayStressStateChanged(context);
            }
        }

        public void PlayThemeChanged(in WorldThemeChangedContext context)
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayThemeChanged(context);
            }
        }

        public void PlayGameOver()
        {
            EnsureInitialized();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.PlayGameOver();
            }
        }

        public void ResetPresentation()
        {
            EnsureInitialized();
            _scoreView?.ResetVisualState();
            _pauseVisualReceiver?.ResetImmediate();
            for (int i = 0; i < _cachedReactors.Count; i++)
            {
                _cachedReactors[i]?.ResetPresentation();
            }
        }
    }
}
