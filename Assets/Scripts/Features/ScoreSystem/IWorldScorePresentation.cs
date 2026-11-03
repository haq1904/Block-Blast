namespace BlockBlast.Features.ScoreSystem
{
    /// <summary>
    /// Passive presentation interface for world-owned score displays.
    /// </summary>
    public interface IWorldScorePresentation
    {
        bool IsReady { get; }
        void SetScoreImmediate(int currentScore);
        void PlayScoreChanged(int currentScore, int gainedPoints);
        void ResetVisualState();
    }
}
