namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Base class for all states managed by GameFlowStateService.
    /// </summary>
    public abstract class GameFlowStateBase : State<GameFlowStateService>
    {
        public abstract GameFlowStateId Id { get; }
        public virtual bool IsStable => false;

        protected GameFlowStateBase(GameFlowStateService core, StateMachine<GameFlowStateService> stateMachine)
            : base(core, stateMachine)
        {
        }
    }

    public sealed class BootstrappingState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Bootstrapping;
        public override bool IsStable => true;
        public BootstrappingState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class IntroState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Intro;
        public override bool IsStable => true;
        public IntroState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class LobbyState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Lobby;
        public override bool IsStable => true;
        public LobbyState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class PlayingState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Playing;
        public override bool IsStable => true;
        public PlayingState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class PausedState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Paused;
        public override bool IsStable => true;
        public PausedState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class GameOverState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.GameOver;
        public override bool IsStable => true;
        public GameOverState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class FaultedState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Faulted;
        public override bool IsStable => true;
        public FaultedState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class LoadingLobbyState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.LoadingLobby;
        public LoadingLobbyState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class EnteringPlayState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.EnteringPlay;
        public EnteringPlayState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class RestartingPlayState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.RestartingPlay;
        public RestartingPlayState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class ReturningToLobbyState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.ReturningToLobby;
        public ReturningToLobbyState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }

    public sealed class RecoveringState : GameFlowStateBase
    {
        public override GameFlowStateId Id => GameFlowStateId.Recovering;
        public RecoveringState(GameFlowStateService core, StateMachine<GameFlowStateService> sm) : base(core, sm) { }
    }
}
