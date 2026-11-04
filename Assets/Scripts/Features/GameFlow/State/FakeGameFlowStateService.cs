using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Navigation;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.State
{
    public sealed class FakeGameFlowStateService : IGameFlowStateService
    {
        private long _sequence;

        public GameFlowStateId CurrentState { get; set; } = GameFlowStateId.Playing;
        public GameFlowStateId LastStableState { get; set; } = GameFlowStateId.Playing;
        public bool IsTransitioning { get; set; }

        public event Action<GameFlowStateChange> StateChanged;

        public List<GameFlowIntent> ReceivedIntents { get; } = new List<GameFlowIntent>();
        public GameFlowIntent LastIntent => ReceivedIntents.Count > 0 ? ReceivedIntents[ReceivedIntents.Count - 1] : default;

        public Func<GameFlowIntent, Task<GameFlowRequestResult>> OnRequestOverride { get; set; }
        public bool AutoTransitionOnRequest { get; set; } = true;

        public void TransitionTo(GameFlowStateId newState, GameFlowIntent cause = default)
        {
            var prev = CurrentState;
            CurrentState = newState;
            if (newState == GameFlowStateId.Intro ||
                newState == GameFlowStateId.Lobby ||
                newState == GameFlowStateId.Playing ||
                newState == GameFlowStateId.Paused ||
                newState == GameFlowStateId.GameOver ||
                newState == GameFlowStateId.Faulted)
            {
                LastStableState = newState;
            }

            var change = new GameFlowStateChange(prev, newState, cause, ++_sequence);
            StateChanged?.Invoke(change);
        }

        public async Task<GameFlowRequestResult> RequestAsync(GameFlowIntent intent)
        {
            ReceivedIntents.Add(intent);

            if (OnRequestOverride != null)
            {
                return await OnRequestOverride(intent);
            }

            if (AutoTransitionOnRequest)
            {
                switch (intent)
                {
                    case GameFlowIntent.Pause:
                        TransitionTo(GameFlowStateId.Paused, intent);
                        break;
                    case GameFlowIntent.Resume:
                        TransitionTo(GameFlowStateId.Playing, intent);
                        break;
                    case GameFlowIntent.ReportGameOver:
                        TransitionTo(GameFlowStateId.GameOver, intent);
                        break;
                    case GameFlowIntent.ReviveSucceeded:
                        TransitionTo(GameFlowStateId.Playing, intent);
                        break;
                    case GameFlowIntent.RestartPlay:
                        TransitionTo(GameFlowStateId.RestartingPlay, intent);
                        TransitionTo(GameFlowStateId.Playing, intent);
                        break;
                    case GameFlowIntent.ReturnHome:
                        TransitionTo(GameFlowStateId.ReturningToLobby, intent);
                        TransitionTo(GameFlowStateId.Lobby, intent);
                        break;
                    case GameFlowIntent.StartPlay:
                        TransitionTo(GameFlowStateId.EnteringPlay, intent);
                        if (ServiceLocator.TryGet<ILobbyPlayTransitionParticipant>(out var participant) && participant != null)
                        {
                            try
                            {
                                await participant.PrepareForPlayAsync(default);
                            }
                            catch (OperationCanceledException)
                            {
                                TransitionTo(GameFlowStateId.Lobby, intent);
                                return GameFlowRequestResult.Failed("Canceled", CurrentState);
                            }
                            catch (Exception)
                            {
                                await participant.RestoreLobbyAfterFailureAsync(default);
                                TransitionTo(GameFlowStateId.Lobby, intent);
                                return GameFlowRequestResult.Failed("Participant failed", CurrentState);
                            }
                        }
                        if (ServiceLocator.TryGet<IGameSceneNavigator>(out var nav) && nav != null)
                        {
                            try
                            {
                                await nav.LoadAsync(GameSceneRoute.Play, SceneTransitionPresentation.None, 0f);
                            }
                            catch (Exception navEx)
                            {
                                Debug.LogException(navEx);
                                if (participant != null)
                                {
                                    await participant.RestoreLobbyAfterFailureAsync(default);
                                }
                                TransitionTo(GameFlowStateId.Lobby, intent);
                                return GameFlowRequestResult.Failed(navEx.Message, CurrentState);
                            }
                        }
                        TransitionTo(GameFlowStateId.Playing, intent);
                        break;
                    case GameFlowIntent.CompleteIntro:
                        TransitionTo(GameFlowStateId.LoadingLobby, intent);
                        TransitionTo(GameFlowStateId.Lobby, intent);
                        break;
                }
            }

            return GameFlowRequestResult.Accepted(CurrentState);
        }
    }
}
