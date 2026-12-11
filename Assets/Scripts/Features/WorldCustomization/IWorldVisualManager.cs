namespace BlockBlast.Features.WorldCustomization
{
    public interface IWorldVisualManager
    {
        bool IsReadyFor(WorldContentPresentation presentation);
        bool TrySetPresentation(WorldContentPresentation presentation, out string error);

        void ApplyScoreSnapshot(in WorldScoreSnapshot snapshot);
        void PlayScoreChanged(in WorldScoreChangedContext context);
        void PlayLineClear(in WorldLineClearContext context);
        void PlayTableClear(in WorldTableClearContext context);
        void PlayComboChanged(in WorldComboContext context);
        void PlayStressStateChanged(in WorldStressContext context);
        void PlayThemeChanged(in WorldThemeChangedContext context) { }
        void PlayGameOver();
        void ResetPresentation();
    }
}
