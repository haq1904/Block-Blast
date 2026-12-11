using BlockBlast.Features.PlayerData;

namespace BlockBlast.Features.PlayerSession
{
    public interface IGameSessionStats
    {
        string GameSessionId { get; }
        int LinesCleared { get; }
        int BlocksPlaced { get; }
        int BestCombo { get; }
        int AllClearCount { get; }
        int MultiLineClearCount { get; }
        int MaxSingleClearLines { get; }
        bool IsCompleted { get; }

        void RecordPlacement(int tilesPlaced, int totalLinesCleared, bool isAllClear = false);
        GameResult Complete(int finalScore, int bestCombo, long completedAtUnixSeconds);
    }
}
