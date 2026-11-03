using System;

/// <summary>
/// Immutable request specifying target scene to reload, base active scene invariant, duration, and presentation.
/// </summary>
public sealed class AdditiveSceneReloadRequest
{
    public int TargetSceneBuildIndex { get; }
    public int BaseActiveSceneBuildIndex { get; }
    public float MinimumVisibleDuration { get; }
    public SceneTransitionPresentation Presentation { get; }

    public AdditiveSceneReloadRequest(
        int targetSceneBuildIndex,
        int baseActiveSceneBuildIndex,
        float minimumVisibleDuration = 0f,
        SceneTransitionPresentation presentation = SceneTransitionPresentation.LoadingScreen)
    {
        TargetSceneBuildIndex = targetSceneBuildIndex;
        BaseActiveSceneBuildIndex = baseActiveSceneBuildIndex;
        MinimumVisibleDuration = Math.Max(0f, minimumVisibleDuration);
        Presentation = presentation;
    }
}
