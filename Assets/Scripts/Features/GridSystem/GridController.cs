using System;
using System.Collections.Generic;
using UnityEngine;

public class GridController : MonoBehaviour, IGridService
{
    private const float StartX = -3.5f;
    private const float StartZ = 1.5f;

    private GridModel model;

    public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
    public event Action<List<CellPlacementData>> OnBlockPlaced;
    public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
    public event Action<List<int>, List<int>> OnPreviewLinesToClear;
    public event Action<int, int, bool> OnPlacementResolved;
    public event Action<List<CellPlacementData>> OnBoardInitialized;
    public event Action<Vector2Int> OnCellReleased;
    public event Action<bool> OnStressStateChanged;
    public event Action OnClearVisualsCompleted;

    [Header("Stress Configuration")]
    [Range(0f, 1f)]
    [SerializeField] private float _stressEnterRatio = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float _stressExitRatio = 0.65f;

    private bool _isInStress;
    private bool _hasActiveClearVisuals;

    public bool IsInStress => _isInStress;
    public bool HasActiveClearVisuals => _hasActiveClearVisuals;
    public float StressEnterRatio => _stressEnterRatio;
    public float StressExitRatio => _stressExitRatio;

    public int GridWidth => model != null ? model.Cols : 8;
    public int GridHeight => model != null ? model.Rows : 8;
    public int OccupiedCellCount => model != null ? model.GetOccupiedCount() : 0;
    public float OccupancyRatio => (model != null && (model.Cols * model.Rows) > 0)
        ? (float)model.GetOccupiedCount() / (model.Cols * model.Rows)
        : 0f;

    private readonly List<int> cachedCandidateRows = new List<int>();
    private readonly List<int> cachedCandidateCols = new List<int>();
    private readonly List<int> emptyLineList = new List<int>();
    private readonly GridAdjacentPair[] adjacentGridPairBuffer = new GridAdjacentPair[112];

    private void Awake()
    {
        model = new GridModel(8, 8);
        ServiceLocator.Register<IGridService>(this);
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<IGridService>(this);
    }

    public void SetStressThresholds(float enterRatio, float exitRatio)
    {
        _stressEnterRatio = Mathf.Clamp01(enterRatio);
        _stressExitRatio = Mathf.Clamp01(exitRatio);
        if (_stressExitRatio > _stressEnterRatio)
        {
            _stressExitRatio = _stressEnterRatio;
        }
    }

    private void OnValidate()
    {
        _stressExitRatio = Mathf.Clamp01(_stressExitRatio);
        _stressEnterRatio = Mathf.Clamp01(_stressEnterRatio);
        if (_stressExitRatio > _stressEnterRatio)
        {
            _stressExitRatio = _stressEnterRatio;
        }
    }

    private void EvaluateStressState()
    {
        float ratio = OccupancyRatio;
        if (!_isInStress && ratio >= _stressEnterRatio)
        {
            _isInStress = true;
            OnStressStateChanged?.Invoke(true);
        }
        else if (_isInStress && ratio <= _stressExitRatio)
        {
            _isInStress = false;
            OnStressStateChanged?.Invoke(false);
        }
    }

    public Vector2Int GetGridPositionFromWorld(Vector3 worldPos)
    {
        int col = Mathf.RoundToInt(worldPos.x - StartX);
        int row = Mathf.RoundToInt(worldPos.z - StartZ);
        return new Vector2Int(col, row);
    }

    public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos)
    {
        float x = gridPos.x + StartX;
        float z = gridPos.y + StartZ;
        return new Vector3(x, -1, z);
    }

    public bool CanPlaceBlocks(List<CellPlacementData> cells) => CanPlaceBlocks(cells, false);

    public bool CanPlaceBlocks(List<CellPlacementData> cells, bool allowClearing)
    {
        if (cells == null || cells.Count == 0) return false;
        foreach (var cell in cells)
        {
            if (!model.IsAvailableForPlacement(cell.gridPos.x, cell.gridPos.y, allowClearing)) return false;
        }
        return true;
    }

    public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => CanPlaceBlocks(gridPositions, false);

    public bool CanPlaceBlocks(List<Vector2Int> gridPositions, bool allowClearing)
    {
        if (gridPositions == null || gridPositions.Count == 0) return false;
        foreach (Vector2Int pos in gridPositions)
        {
            if (!model.IsAvailableForPlacement(pos.x, pos.y, allowClearing)) return false;
        }
        return true;
    }

    public bool IsCellOccupied(int col, int row)
    {
        if (model == null || !model.IsWithinBounds(col, row)) return false;
        return model.IsOccupied(col, row);
    }

    public bool IsCellClearing(int col, int row)
    {
        if (model == null || !model.IsWithinBounds(col, row)) return false;
        return model.IsClearing(col, row);
    }

    public void ReleaseClearingCell(Vector2Int gridPos)
    {
        if (model != null && model.IsWithinBounds(gridPos.x, gridPos.y))
        {
            model.SetClearing(gridPos.x, gridPos.y, false);
            OnCellReleased?.Invoke(gridPos);
        }
    }

    public void ReleaseAllClearingCells()
    {
        if (model == null) return;
        for (int col = 0; col < model.Cols; col++)
        {
            for (int row = 0; row < model.Rows; row++)
            {
                if (model.IsClearing(col, row))
                {
                    model.SetClearing(col, row, false);
                    OnCellReleased?.Invoke(new Vector2Int(col, row));
                }
            }
        }
    }

    public void NotifyClearVisualsCompleted()
    {
        if (!_hasActiveClearVisuals) return;
        _hasActiveClearVisuals = false;
        OnClearVisualsCompleted?.Invoke();
    }

    public void RequestPreview(List<CellPlacementData> cells)
    {
        bool isValid = CanPlaceBlocks(cells);
        OnPreviewStateChanged?.Invoke(isValid, cells);

        if (isValid && cells != null && cells.Count > 0)
        {
            model.GetPotentialLineClears(cells, cachedCandidateRows, cachedCandidateCols);
            OnPreviewLinesToClear?.Invoke(cachedCandidateRows, cachedCandidateCols);
        }
        else
        {
            OnPreviewLinesToClear?.Invoke(emptyLineList, emptyLineList);
        }
    }

    public void RequestPreview(List<Vector2Int> gridPositions)
    {
        List<CellPlacementData> cells = new List<CellPlacementData>();
        if (gridPositions != null)
        {
            for (int i = 0; i < gridPositions.Count; i++)
            {
                cells.Add(new CellPlacementData(gridPositions[i], "", 0));
            }
        }
        RequestPreview(cells);
    }

    public void PlaceBlocks(List<CellPlacementData> cells)
    {
        if (!CanPlaceBlocks(cells)) return;

        // Reset any pending pre-clear indicators
        OnPreviewLinesToClear?.Invoke(emptyLineList, emptyLineList);

        // 1. Record data in model
        foreach (var cell in cells)
        {
            model.SetOccupied(cell.gridPos.x, cell.gridPos.y, true, cell.blockTypeId, cell.variantIndex, cell.rotationY);
        }

        // Broadcast placement event to View
        OnBlockPlaced?.Invoke(cells);

        // 2. Scan rows and columns for full lines
        List<int> clearedRows = new List<int>();
        List<int> clearedCols = new List<int>();

        HashSet<int> rowsToCheck = new HashSet<int>();
        HashSet<int> colsToCheck = new HashSet<int>();

        foreach (var cell in cells)
        {
            rowsToCheck.Add(cell.gridPos.y);
            colsToCheck.Add(cell.gridPos.x);
        }

        foreach (int row in rowsToCheck)
        {
            if (model.IsRowFull(row)) clearedRows.Add(row);
        }

        foreach (int col in colsToCheck)
        {
            if (model.IsColFull(col)) clearedCols.Add(col);
        }

        // 3. Clear data and broadcast clear event
        if (clearedRows.Count > 0 || clearedCols.Count > 0)
        {
            foreach (int row in clearedRows)
            {
                model.ClearRow(row, markClearing: true);
            }

            foreach (int col in clearedCols)
            {
                model.ClearCol(col, markClearing: true);
            }

            List<Vector3> comboVFXPositions = GetComboVFXPositions(clearedRows, clearedCols);
            _hasActiveClearVisuals = OnLinesCleared != null;
            OnLinesCleared?.Invoke(clearedRows, clearedCols, comboVFXPositions);
        }

        // 4. Broadcast placement resolution for ScoreSystem and game flow
        int totalLinesCleared = clearedRows.Count + clearedCols.Count;
        bool isAllClear = model.GetOccupiedCount() == 0;
        OnPlacementResolved?.Invoke(cells.Count, totalLinesCleared, isAllClear);
        EvaluateStressState();
    }

    public void PlaceBlocks(List<Vector2Int> gridPositions)
    {
        List<CellPlacementData> cells = new List<CellPlacementData>();
        if (gridPositions != null)
        {
            for (int i = 0; i < gridPositions.Count; i++)
            {
                cells.Add(new CellPlacementData(gridPositions[i], "", 0));
            }
        }
        PlaceBlocks(cells);
    }

    public bool TryInitializeBoard(List<CellPlacementData> cells)
    {
        if (model == null || model.GetOccupiedCount() > 0) return false;
        if (cells == null || cells.Count == 0) return false;

        var seen = new HashSet<Vector2Int>();
        foreach (var cell in cells)
        {
            if (!model.IsWithinBounds(cell.gridPos.x, cell.gridPos.y)) return false;
            if (!seen.Add(cell.gridPos)) return false;
        }

        foreach (var cell in cells)
        {
            model.SetOccupied(cell.gridPos.x, cell.gridPos.y, true, cell.blockTypeId, cell.variantIndex, cell.rotationY);
        }

        OnBoardInitialized?.Invoke(cells);
        EvaluateStressState();
        return true;
    }

    public List<Vector3> GetComboVFXPositions(List<int> rows, List<int> cols)
    {
        List<Vector3> positions = new List<Vector3>();
        int totalLines = (rows != null ? rows.Count : 0) + (cols != null ? cols.Count : 0);
        if (totalLines < 2) return positions;

        // If intersecting rows and columns are cleared simultaneously, return all intersection points
        if (rows != null && cols != null && rows.Count > 0 && cols.Count > 0)
        {
            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < cols.Count; c++)
                {
                    positions.Add(GetWorldPositionFromGrid(new Vector2Int(cols[c], rows[r])));
                }
            }
        }
        else
        {
            // Parallel rows or parallel columns: compute geometric center of cleared lines
            Vector3 centerWorld = Vector3.zero;
            int count = 0;

            if (rows != null && rows.Count > 0)
            {
                for (int r = 0; r < rows.Count; r++)
                {
                    for (int c = 0; c < 8; c++)
                    {
                        centerWorld += GetWorldPositionFromGrid(new Vector2Int(c, rows[r]));
                        count++;
                    }
                }
            }
            else if (cols != null && cols.Count > 0)
            {
                for (int c = 0; c < cols.Count; c++)
                {
                    for (int r = 0; r < 8; r++)
                    {
                        centerWorld += GetWorldPositionFromGrid(new Vector2Int(cols[c], r));
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                positions.Add(centerWorld / count);
            }
        }

        return positions;
    }

    public Vector3 GetWorldCenter(List<Vector2Int> gridPositions)
    {
        if (gridPositions == null || gridPositions.Count == 0) return Vector3.zero;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < gridPositions.Count; i++)
        {
            sum += GetWorldPositionFromGrid(gridPositions[i]);
        }
        return sum / gridPositions.Count;
    }

    public List<PlacementEdgeData> GetExposedEdges(List<CellPlacementData> cells)
    {
        var result = new List<PlacementEdgeData>();
        if (cells == null || cells.Count == 0 || model == null) return result;

        var gridPositions = new List<Vector2Int>(cells.Count);
        for (int i = 0; i < cells.Count; i++)
        {
            gridPositions.Add(cells[i].gridPos);
        }

        List<DiscreteGridEdge> discreteEdges = model.GetExposedEdges(gridPositions);

        for (int i = 0; i < discreteEdges.Count; i++)
        {
            DiscreteGridEdge edge = discreteEdges[i];
            Vector3 cellCenter = GetWorldPositionFromGrid(edge.gridPos);
            Vector3 edgeOffset;
            float rotY;

            switch (edge.direction)
            {
                case GridEdgeDirection.North:
                    edgeOffset = new Vector3(0f, 0f, 0.5f);
                    rotY = 0f;
                    break;
                case GridEdgeDirection.South:
                    edgeOffset = new Vector3(0f, 0f, -0.5f);
                    rotY = 180f;
                    break;
                case GridEdgeDirection.East:
                    edgeOffset = new Vector3(0.5f, 0f, 0f);
                    rotY = 90f;
                    break;
                case GridEdgeDirection.West:
                    edgeOffset = new Vector3(-0.5f, 0f, 0f);
                    rotY = 270f;
                    break;
                default:
                    continue;
            }

            result.Add(new PlacementEdgeData(
                cellCenter + edgeOffset,
                Quaternion.Euler(0f, rotY, 0f)
            ));
        }

        return result;
    }

    public int GetIdleCandidateCells(Vector2Int[] buffer)
    {
        if (model == null || buffer == null || buffer.Length == 0) return 0;
        return model.CollectOccupiedNonClearingCells(buffer);
    }

    public int GetIdleAdjacentPairs(BoardAdjacentWorldPair[] buffer)
    {
        if (model == null || buffer == null || buffer.Length == 0) return 0;
        int pairCount = model.CollectOccupiedAdjacentPairs(adjacentGridPairBuffer);
        int writeCount = Mathf.Min(pairCount, buffer.Length);
        for (int i = 0; i < writeCount; i++)
        {
            GridAdjacentPair pair = adjacentGridPairBuffer[i];
            Vector3 worldA = GetWorldPositionFromGrid(pair.CellA);
            Vector3 worldB = GetWorldPositionFromGrid(pair.CellB);
            buffer[i] = new BoardAdjacentWorldPair(pair.CellA, pair.CellB, worldA, worldB);
        }
        return writeCount;
    }
}
