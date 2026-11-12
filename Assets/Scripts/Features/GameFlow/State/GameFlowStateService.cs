using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Audio;
using BlockBlast.Features.GameFlow.Navigation;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Persistent coordinator owning the global game flow state machine, transition authorization,
    /// and scene lifecycle execution.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameFlowStateService : MonoBehaviour, IGameFlowStateService
    {
        private StateMachine<GameFlowStateService> _stateMachine;
        private Dictionary<GameFlowStateId, GameFlowStateBase> _states;
        private readonly CancellationTokenSource _shutdownCts = new CancellationTokenSource();
        private bool _isShuttingDown;

        private IGameSceneNavigator _navigator;
        private ILobbyPlayTransitionParticipant _testParticipant;

        private long _sequence;
        private bool _isActionInFlight;
        private bool _isRegistered;

        public GameFlowStateId CurrentState
        {
            get
            {
                if (_stateMachine == null) InitializeStateMachine();
                return _stateMachine.CurrentState is GameFlowStateBase s ? s.Id : GameFlowStateId.Bootstrapping;
            }
        }

        public GameFlowStateId LastStableState { get; private set; } = GameFlowStateId.Bootstrapping;

        public bool IsTransitioning =>
            _isActionInFlight ||
            CurrentState is GameFlowStateId.LoadingLobby
                or GameFlowStateId.EnteringPlay
                or GameFlowStateId.RestartingPlay
                or GameFlowStateId.ReturningToLobby
                or GameFlowStateId.Recovering;

        public event Action<GameFlowStateChange> StateChanged;

        private void Awake()
        {
            if (ServiceLocator.TryGet<IGameFlowStateService>(out var existing) && existing != null && !ReferenceEquals(existing, this))
            {
                Debug.LogWarning("[GameFlowStateService] Duplicate IGameFlowStateService found. Destroying component.", this);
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

            InitializeStateMachine();
            ServiceLocator.Register<IGameFlowStateService>(this);
            _isRegistered = true;
        }

        private void OnDestroy()
        {
            _isShuttingDown = true;
            _shutdownCts.Cancel();
            _shutdownCts.Dispose();

            if (_isRegistered)
            {
                ServiceLocator.Unregister<IGameFlowStateService>(this);
                _isRegistered = false;
            }
        }

        public void InitializeForTest(
            IGameSceneNavigator navigator,
            ILobbyPlayTransitionParticipant participant = null,
            GameFlowStateId startingState = GameFlowStateId.Bootstrapping)
        {
            _navigator = navigator;
            _testParticipant = participant;
            InitializeStateMachine();

            if (startingState != GameFlowStateId.Bootstrapping)
            {
                _stateMachine.ChangeState(_states[startingState]);
                if (_states[startingState].IsStable)
                {
                    LastStableState = startingState;
                }
            }
        }

        private void InitializeStateMachine()
        {
            if (_stateMachine != null) return;
            _stateMachine = new StateMachine<GameFlowStateService>();
            _states = new Dictionary<GameFlowStateId, GameFlowStateBase>
            {
                { GameFlowStateId.Bootstrapping, new BootstrappingState(this, _stateMachine) },
                { GameFlowStateId.Intro, new IntroState(this, _stateMachine) },
                { GameFlowStateId.Lobby, new LobbyState(this, _stateMachine) },
                { GameFlowStateId.Playing, new PlayingState(this, _stateMachine) },
                { GameFlowStateId.Paused, new PausedState(this, _stateMachine) },
                { GameFlowStateId.GameOver, new GameOverState(this, _stateMachine) },
                { GameFlowStateId.Faulted, new FaultedState(this, _stateMachine) },
                { GameFlowStateId.LoadingLobby, new LoadingLobbyState(this, _stateMachine) },
                { GameFlowStateId.EnteringPlay, new EnteringPlayState(this, _stateMachine) },
                { GameFlowStateId.RestartingPlay, new RestartingPlayState(this, _stateMachine) },
                { GameFlowStateId.ReturningToLobby, new ReturningToLobbyState(this, _stateMachine) },
                { GameFlowStateId.Recovering, new RecoveringState(this, _stateMachine) }
            };

            _stateMachine.Initialize(_states[GameFlowStateId.Bootstrapping]);
            LastStableState = GameFlowStateId.Bootstrapping;
        }

        private bool IsShutdownOrCancelled(CancellationToken token = default)
        {
            return this == null || _isShuttingDown || token.IsCancellationRequested;
        }

        public async Task<GameFlowRequestResult> RequestAsync(GameFlowIntent intent)
        {
            if (IsShutdownOrCancelled())
            {
                return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
            }

            if (_stateMachine == null) InitializeStateMachine();

            if (_isActionInFlight || IsTransitioning)
            {
                return GameFlowRequestResult.Rejected("A game flow transition is currently in progress.", CurrentState);
            }

            if (!IsValidIntent(CurrentState, intent))
            {
                return GameFlowRequestResult.Rejected($"Intent '{intent}' is not valid from state '{CurrentState}'.", CurrentState);
            }

            _isActionInFlight = true;

            try
            {
                return await ExecuteIntentAsync(intent);
            }
            finally
            {
                _isActionInFlight = false;
            }
        }

        private static bool IsValidIntent(GameFlowStateId currentState, GameFlowIntent intent)
        {
            return currentState switch
            {
                GameFlowStateId.Bootstrapping => intent is GameFlowIntent.InitializeIntro
                    or GameFlowIntent.InitializeLobby
                    or GameFlowIntent.InitializePlay,
                GameFlowStateId.Intro => intent == GameFlowIntent.CompleteIntro,
                GameFlowStateId.Lobby => intent == GameFlowIntent.StartPlay,
                GameFlowStateId.Playing => intent is GameFlowIntent.Pause or GameFlowIntent.ReportGameOver,
                GameFlowStateId.Paused => intent is GameFlowIntent.Resume or GameFlowIntent.RestartPlay or GameFlowIntent.ReturnHome,
                GameFlowStateId.GameOver => intent is GameFlowIntent.ReviveSucceeded or GameFlowIntent.RestartPlay or GameFlowIntent.ReturnHome,
                _ => false
            };
        }

        private static bool IsParticipantAlive(ILobbyPlayTransitionParticipant participant)
        {
            if (participant == null) return false;
            if (participant is UnityEngine.Object unityObj)
            {
                return unityObj != null;
            }
            return true;
        }

        private async Task<GameFlowRequestResult> ExecuteIntentAsync(GameFlowIntent intent)
        {
            if (_isShuttingDown)
            {
                return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
            }

            // Immediate in-scene state transitions
            if (intent == GameFlowIntent.Pause)
            {
                TransitionTo(GameFlowStateId.Paused, intent, isStable: true);
                return GameFlowRequestResult.Accepted(CurrentState);
            }

            if (intent == GameFlowIntent.Resume)
            {
                TransitionTo(GameFlowStateId.Playing, intent, isStable: true);
                return GameFlowRequestResult.Accepted(CurrentState);
            }

            if (intent == GameFlowIntent.ReportGameOver)
            {
                TransitionTo(GameFlowStateId.GameOver, intent, isStable: true);
                return GameFlowRequestResult.Accepted(CurrentState);
            }

            if (intent == GameFlowIntent.ReviveSucceeded)
            {
                TransitionTo(GameFlowStateId.Playing, intent, isStable: true);
                return GameFlowRequestResult.Accepted(CurrentState);
            }

            // Route-changing transitions
            var navigator = ResolveNavigator();
            if (navigator == null)
            {
                return GameFlowRequestResult.Failed("IGameSceneNavigator not found in ServiceLocator.", CurrentState);
            }

            CancellationToken lifetimeToken = _shutdownCts.Token;

            switch (intent)
            {
                case GameFlowIntent.InitializeIntro:
                {
                    try
                    {
                        await navigator.LoadAsync(GameSceneRoute.Intro, SceneTransitionPresentation.None, 0f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Intro, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Intro, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.InitializeLobby:
                {
                    TransitionTo(GameFlowStateId.LoadingLobby, intent, isStable: false);
                    try
                    {
                        await navigator.LoadAsync(GameSceneRoute.Lobby, SceneTransitionPresentation.None, 0f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Lobby, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Lobby, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.InitializePlay:
                {
                    TransitionTo(GameFlowStateId.EnteringPlay, intent, isStable: false);
                    try
                    {
                        await navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Playing, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Play, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.CompleteIntro:
                {
                    TransitionTo(GameFlowStateId.LoadingLobby, intent, isStable: false);
                    try
                    {
                        await navigator.LoadAsync(GameSceneRoute.Lobby, SceneTransitionPresentation.LoadingScreen, 0.5f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Lobby, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Lobby, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.StartPlay:
                {
                    TransitionTo(GameFlowStateId.EnteringPlay, intent, isStable: false);

                    // Pre-commit participant preparation
                    var participant = ResolveParticipant();
                    if (participant != null && IsParticipantAlive(participant))
                    {
                        try
                        {
                            await participant.PrepareForPlayAsync(lifetimeToken);
                        }
                        catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                        {
                            return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                        }
                        catch (Exception preCommitEx)
                        {
                            if (IsShutdownOrCancelled(lifetimeToken) || preCommitEx is OperationCanceledException)
                            {
                                return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                            }

                            Debug.LogWarning($"[GameFlowStateService] Lobby preparation failed: {preCommitEx.Message}. Restoring Lobby.", this);
                            if (IsParticipantAlive(participant))
                            {
                                try
                                {
                                    await participant.RestoreLobbyAfterFailureAsync(lifetimeToken);
                                }
                                catch (Exception restoreEx)
                                {
                                    if (!IsShutdownOrCancelled(lifetimeToken))
                                    {
                                        Debug.LogError($"[GameFlowStateService] Failed to restore Lobby: {restoreEx.Message}", this);
                                    }
                                }
                            }

                            TransitionTo(LastStableState, intent, isStable: true);
                            return GameFlowRequestResult.Failed($"Pre-commit preparation failed: {preCommitEx.Message}", CurrentState);
                        }
                    }

                    if (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }

                    try
                    {
                        await navigator.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Playing, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Play, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.RestartPlay:
                {
                    TransitionTo(GameFlowStateId.RestartingPlay, intent, isStable: false);
                    try
                    {
                        await navigator.ReloadPlayAsync(SceneTransitionPresentation.LoadingScreen, 0f, lifetimeToken);
                        TransitionTo(GameFlowStateId.Playing, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Play, ex, lifetimeToken);
                    }
                }

                case GameFlowIntent.ReturnHome:
                {
                    TransitionTo(GameFlowStateId.ReturningToLobby, intent, isStable: false);
                    try
                    {
                        ServiceLocator.TryGet<IGameMusicService>(out var musicService);
                        Task musicTask = musicService != null
                            ? musicService.TransitionToLobbyAsync(lifetimeToken)
                            : Task.CompletedTask;

                        await navigator.LoadAsync(GameSceneRoute.Lobby, SceneTransitionPresentation.LoadingScreen, 0f, lifetimeToken);
                        await musicTask;

                        TransitionTo(GameFlowStateId.Lobby, intent, isStable: true);
                        return GameFlowRequestResult.Accepted(CurrentState);
                    }
                    catch (OperationCanceledException) when (IsShutdownOrCancelled(lifetimeToken))
                    {
                        return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                    }
                    catch (Exception ex)
                    {
                        return await HandleRouteFailureAsync(intent, GameSceneRoute.Lobby, ex, lifetimeToken);
                    }
                }

                default:
                    return GameFlowRequestResult.Rejected($"Unhandled intent: {intent}", CurrentState);
            }
        }

        private async Task<GameFlowRequestResult> HandleRouteFailureAsync(
            GameFlowIntent cause,
            GameSceneRoute fallbackRoute,
            Exception failureException,
            CancellationToken cancellationToken = default)
        {
            if (IsShutdownOrCancelled(cancellationToken))
            {
                return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
            }

            Debug.LogError($"[GameFlowStateService] Route transition failed for intent '{cause}': {failureException.Message}. Attempting recovery.", this);

            TransitionTo(GameFlowStateId.Recovering, cause, isStable: false);

            var navigator = ResolveNavigator();
            if (navigator != null)
            {
                try
                {
                    await navigator.LoadAsync(fallbackRoute, SceneTransitionPresentation.LoadingScreen, 0f, cancellationToken);
                    GameFlowStateId recoveredState = fallbackRoute == GameSceneRoute.Play
                        ? GameFlowStateId.Playing
                        : GameFlowStateId.Lobby;

                    TransitionTo(recoveredState, cause, isStable: true);
                    return GameFlowRequestResult.Accepted(CurrentState);
                }
                catch (OperationCanceledException) when (IsShutdownOrCancelled(cancellationToken))
                {
                    return GameFlowRequestResult.Rejected("Game flow is shutting down.", CurrentState);
                }
                catch (Exception recoveryEx)
                {
                    Debug.LogError($"[GameFlowStateService] Recovery failed: {recoveryEx.Message}", this);
                }
            }

            TransitionTo(GameFlowStateId.Faulted, cause, isStable: true);
            return GameFlowRequestResult.Failed($"Transition and recovery failed: {failureException.Message}", CurrentState);
        }

        private void TransitionTo(GameFlowStateId targetState, GameFlowIntent cause, bool isStable)
        {
            if (IsShutdownOrCancelled()) return;

            var previous = CurrentState;
            _stateMachine.ChangeState(_states[targetState]);

            if (isStable)
            {
                LastStableState = targetState;
            }

            _sequence++;
            var change = new GameFlowStateChange(previous, targetState, cause, _sequence);
            DispatchStateChanged(change);
        }

        private void DispatchStateChanged(GameFlowStateChange change)
        {
            if (StateChanged == null) return;

            var delegates = StateChanged.GetInvocationList();
            for (int i = 0; i < delegates.Length; i++)
            {
                try
                {
                    ((Action<GameFlowStateChange>)delegates[i])(change);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex, this);
                }
            }
        }

        private IGameSceneNavigator ResolveNavigator()
        {
            if (_navigator != null) return _navigator;
            ServiceLocator.TryGet(out _navigator);
            return _navigator;
        }

        private ILobbyPlayTransitionParticipant ResolveParticipant()
        {
            if (_testParticipant != null) return _testParticipant;
            ServiceLocator.TryGet<ILobbyPlayTransitionParticipant>(out var p);
            return p;
        }
    }
}
