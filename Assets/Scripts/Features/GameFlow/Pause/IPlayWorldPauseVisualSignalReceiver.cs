namespace BlockBlast.Features.GameFlow.Pause
{
    /// <summary>
    /// Passive presentation receiver in world content scene that handles press feedback
    /// in response to visual signals from the pause controller.
    /// </summary>
    public interface IPlayWorldPauseVisualSignalReceiver
    {
        void PlayPressFeedback();
        void ResetImmediate();
    }
}
