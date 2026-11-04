using System;
using System.Threading.Tasks;

namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Persistent source of truth for the global game flow state and state transition requests.
    /// </summary>
    public interface IGameFlowStateService
    {
        GameFlowStateId CurrentState { get; }
        GameFlowStateId LastStableState { get; }
        bool IsTransitioning { get; }
        event Action<GameFlowStateChange> StateChanged;
        Task<GameFlowRequestResult> RequestAsync(GameFlowIntent intent);
    }
}
