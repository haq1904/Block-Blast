namespace BlockBlast.Features.GameFlow.State
{
    /// <summary>
    /// Immutable payload describing a successful transition between game flow states.
    /// </summary>
    public readonly struct GameFlowStateChange
    {
        public GameFlowStateId Previous { get; }
        public GameFlowStateId Current { get; }
        public GameFlowIntent Cause { get; }
        public long Sequence { get; }

        public GameFlowStateChange(GameFlowStateId previous, GameFlowStateId current, GameFlowIntent cause, long sequence)
        {
            Previous = previous;
            Current = current;
            Cause = cause;
            Sequence = sequence;
        }

        public override string ToString() =>
            $"[GameFlowStateChange #{Sequence}: {Previous} -> {Current} via {Cause}]";
    }
}
