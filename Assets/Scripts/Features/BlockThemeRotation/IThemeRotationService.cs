using System;

public readonly struct ThemeRotatedEvent
{
    public readonly string PreviousThemeId;
    public readonly string NewThemeId;
    public readonly int RotationCount;
    public readonly float TransitionDuration;

    public ThemeRotatedEvent(string previousThemeId, string newThemeId, int rotationCount, float transitionDuration)
    {
        PreviousThemeId = previousThemeId ?? string.Empty;
        NewThemeId = newThemeId ?? string.Empty;
        RotationCount = rotationCount;
        TransitionDuration = transitionDuration;
    }
}

public interface IThemeRotationService
{
    bool IsRotationPending { get; }
    int RotationCount { get; }
    event Action<ThemeRotatedEvent> OnThemeRotated;
    void CommitPendingAfterPlacement();
}
