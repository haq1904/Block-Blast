using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// World-space snapshot of two orthogonally adjacent occupied cells for paired board idle interactions.
/// </summary>
public readonly struct BoardAdjacentWorldPair
{
    public readonly Vector2Int CellA;
    public readonly Vector2Int CellB;
    public readonly Vector3 WorldPosA;
    public readonly Vector3 WorldPosB;
    public readonly Vector3 WorldDirAToB;

    public BoardAdjacentWorldPair(Vector2Int cellA, Vector2Int cellB, Vector3 worldPosA, Vector3 worldPosB)
    {
        CellA = cellA;
        CellB = cellB;
        WorldPosA = worldPosA;
        WorldPosB = worldPosB;
        Vector3 delta = worldPosB - worldPosA;
        delta.y = 0f;
        WorldDirAToB = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.right;
    }
}

public interface IGridService
{
    // --- PROPERTIES ---
    int GridWidth { get; }
    int GridHeight { get; }
    int OccupiedCellCount { get; }
    float OccupancyRatio { get; }
    bool IsInStress => false;
    bool HasActiveClearVisuals => false;

    // --- EVENTS (View listeners) ---
    event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
    event Action<List<CellPlacementData>> OnBlockPlaced;
    event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
    event Action<List<int>, List<int>> OnPreviewLinesToClear;
    event Action<int, int, bool> OnPlacementResolved; // (tilesPlaced, totalLinesCleared, isAllClear)
    event Action<List<CellPlacementData>> OnBoardInitialized { add { } remove { } }
    event Action<Vector2Int> OnCellReleased { add { } remove { } }
    event Action<bool> OnStressStateChanged { add { } remove { } }
    event Action OnClearVisualsCompleted { add { } remove { } }

    // --- COMMANDS (Invoked by Block/Input) ---
    Vector2Int GetGridPositionFromWorld(Vector3 worldPos);
    Vector3 GetWorldPositionFromGrid(Vector2Int gridPos);
    bool CanPlaceBlocks(List<CellPlacementData> cells);
    bool CanPlaceBlocks(List<CellPlacementData> cells, bool allowClearing) => CanPlaceBlocks(cells);
    bool CanPlaceBlocks(List<Vector2Int> gridPositions);
    bool CanPlaceBlocks(List<Vector2Int> gridPositions, bool allowClearing) => CanPlaceBlocks(gridPositions);
    bool IsCellOccupied(int col, int row);
    bool IsCellClearing(int col, int row) => false;
    void ReleaseClearingCell(Vector2Int gridPos) { }
    void ReleaseAllClearingCells() { }
    void NotifyClearVisualsCompleted() { }
    void RequestPreview(List<CellPlacementData> cells);
    void RequestPreview(List<Vector2Int> gridPositions);
    void PlaceBlocks(List<CellPlacementData> cells);
    void PlaceBlocks(List<Vector2Int> gridPositions);
    bool TryInitializeBoard(List<CellPlacementData> cells) => false;

    // --- PRESENTATION HELPERS (Humble View Support) ---
    List<Vector3> GetComboVFXPositions(List<int> rows, List<int> cols) => new List<Vector3>();
    Vector3 GetWorldCenter(List<Vector2Int> gridPositions) => Vector3.zero;
    List<PlacementEdgeData> GetExposedEdges(List<CellPlacementData> cells) => new List<PlacementEdgeData>();
    int GetIdleCandidateCells(Vector2Int[] buffer) => 0;
    int GetIdleAdjacentPairs(BoardAdjacentWorldPair[] buffer) => 0;
}
