namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Result of an intent transition request indicating acceptance, rejection, or failure.
    /// </summary>
    public readonly struct GameFlowRequestResult
    {
        public bool IsSuccess { get; }
        public string RejectionReason { get; }
        public GameFlowStateId ResultingState { get; }

        private GameFlowRequestResult(bool isSuccess, string rejectionReason, GameFlowStateId resultingState)
        {
            IsSuccess = isSuccess;
            RejectionReason = rejectionReason;
            ResultingState = resultingState;
        }

        public static GameFlowRequestResult Accepted(GameFlowStateId resultingState) =>
            new GameFlowRequestResult(true, null, resultingState);

        public static GameFlowRequestResult Rejected(string reason, GameFlowStateId currentState) =>
            new GameFlowRequestResult(false, reason, currentState);

        public static GameFlowRequestResult Failed(string error, GameFlowStateId currentState) =>
            new GameFlowRequestResult(false, error, currentState);

        public override string ToString() =>
            IsSuccess
                ? $"[Accepted: State={ResultingState}]"
                : $"[Rejected: Reason='{RejectionReason}', State={ResultingState}]";
    }
}
