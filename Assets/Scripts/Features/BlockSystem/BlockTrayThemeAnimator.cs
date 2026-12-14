using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Manages per-cell pivot containers, pooled cell lifecycles, and per-cell DOTween reskin
/// sequences for BlockView so individual cubes animate independently during theme transitions.
/// </summary>
public sealed class BlockTrayThemeAnimator
{
    private readonly List<Transform> _cellPivots = new List<Transform>();
    private readonly List<Vector3> _cellCanonicalLocalPositions = new List<Vector3>();
    private readonly List<GameObject> _activeCells = new List<GameObject>();
    private readonly List<Sequence> _activeSequences = new List<Sequence>();
    private readonly List<Sequence> _killScratchBuffer = new List<Sequence>();

    private IPoolService _poolService;
    private IBlockService _blockService;
    private bool _isKilling;

    public void SpawnShapeCells(
        Transform shapeRoot,
        List<(int x, int y)> offsets,
        Vector2 center,
        int[] variantIds,
        int[] rotationsY)
    {
        if (offsets == null)
        {
            DeactivateUnusedPivots(0);
            return;
        }

        EnsureServices();
        for (int i = 0; i < offsets.Count; i++)
        {
            var offset = offsets[i];
            int variantId = (variantIds != null && i < variantIds.Length) ? variantIds[i] : 0;
            int rotY = (rotationsY != null && i < rotationsY.Length) ? rotationsY[i] : 0;
            Vector3 localPos = new Vector3(offset.x - center.x, 0f, offset.y - center.y);
            Transform pivot = EnsurePivotForCell(i, shapeRoot, localPos);
            _activeCells.Add(SpawnCellUnderPivot(pivot, variantId, rotY, shapeRoot.name));
        }

        DeactivateUnusedPivots(offsets.Count);
    }

    public void RebuildAllCells(
        Transform shapeRoot,
        List<(int x, int y)> offsets,
        Vector2 center,
        int[] variantIds,
        int[] rotationsY)
    {
        ReturnActiveCellsToPool();
        SpawnShapeCells(shapeRoot, offsets, center, variantIds, rotationsY);
    }

    public void RebuildSingleCellAt(
        Transform shapeRoot,
        int cellIndex,
        List<(int x, int y)> offsets,
        Vector2 center,
        int[] variantIds,
        int[] rotationsY)
    {
        if (offsets == null || (uint)cellIndex >= (uint)offsets.Count || (uint)cellIndex >= (uint)_activeCells.Count)
        {
            return;
        }

        EnsureServices();
        ReleasePooledCell(_activeCells[cellIndex]);

        var offset = offsets[cellIndex];
        Vector3 localPos = new Vector3(offset.x - center.x, 0f, offset.y - center.y);
        // Preserve active pivot transform and running reskin Sequence so the swapped cell inherits live animation progress.
        Transform pivot = EnsurePivotForCell(cellIndex, shapeRoot, localPos, resetTransform: false);
        int variantId = (variantIds != null && cellIndex < variantIds.Length) ? variantIds[cellIndex] : 0;
        int rotY = (rotationsY != null && cellIndex < rotationsY.Length) ? rotationsY[cellIndex] : 0;
        _activeCells[cellIndex] = SpawnCellUnderPivot(pivot, variantId, rotY, shapeRoot.name);
    }

    public void ReturnActiveCellsToPool()
    {
        EnsureServices();
        for (int i = 0; i < _activeCells.Count; i++)
        {
            ReleasePooledCell(_activeCells[i]);
        }
        _activeCells.Clear();
        DeactivateUnusedPivots(0);
    }

    public void KillCellTweensOnDestroy()
    {
        KillAndRestorePivots();
        for (int i = 0; i < _activeCells.Count; i++)
        {
            GameObject cell = _activeCells[i];
            if (cell != null)
            {
                cell.transform.DOKill();
            }
        }
    }

    public void PlayPerCellReskin(
        ThemeTransitionSO transition,
        TrayThemeTransitionAnimationSO animation,
        int slotOrderIndex,
        Action<int> onSwapSingleCell,
        Action onAllCellsSwappedFallback,
        Action onComplete)
    {
        KillAndRestorePivots();

        int validCount = Mathf.Min(_activeCells.Count, _cellPivots.Count);
        if (transition == null || validCount <= 0)
        {
            onAllCellsSwappedFallback?.Invoke();
            onComplete?.Invoke();
            return;
        }

        int remaining = validCount;
        bool shapeCompleted = false;

        for (int i = 0; i < validCount; i++)
        {
            Transform pivot = _cellPivots[i];
            if (pivot == null)
            {
                if (--remaining <= 0 && !shapeCompleted)
                {
                    shapeCompleted = true;
                    _activeSequences.Clear();
                    onComplete?.Invoke();
                }
                continue;
            }

            Vector3 baseLocalPos = _cellCanonicalLocalPositions[i];
            int capturedIndex = i;
            bool cellFinished = false;

            Sequence seq = transition.PlayTrayReskinSequence(
                animation,
                pivot,
                slotOrderIndex,
                capturedIndex,
                baseLocalPos,
                Vector3.one,
                () => onSwapSingleCell?.Invoke(capturedIndex),
                () =>
                {
                    if (cellFinished) return;
                    cellFinished = true;
                    if (--remaining <= 0 && !shapeCompleted)
                    {
                        shapeCompleted = true;
                        _activeSequences.Clear();
                        onComplete?.Invoke();
                    }
                });

            if (seq != null && seq.IsActive())
            {
                _activeSequences.Add(seq);
            }
        }
    }

    public void KillAndRestorePivots()
    {
        if (_isKilling) return;
        _isKilling = true;

        try
        {
            if (_activeSequences.Count > 0)
            {
                _killScratchBuffer.Clear();
                _killScratchBuffer.AddRange(_activeSequences);
                _activeSequences.Clear();

                for (int i = 0; i < _killScratchBuffer.Count; i++)
                {
                    Sequence seq = _killScratchBuffer[i];
                    if (seq != null && seq.IsActive())
                    {
                        seq.Kill(false);
                    }
                }
                _killScratchBuffer.Clear();
            }

            for (int i = 0; i < _cellPivots.Count; i++)
            {
                Transform pivot = _cellPivots[i];
                if (pivot == null) continue;

                pivot.DOKill(false);
                pivot.localPosition = i < _cellCanonicalLocalPositions.Count
                    ? _cellCanonicalLocalPositions[i]
                    : Vector3.zero;
                pivot.localRotation = Quaternion.identity;
                pivot.localScale = Vector3.one;
            }
        }
        finally
        {
            _isKilling = false;
        }
    }

    private Transform EnsurePivotForCell(
        int index,
        Transform shapeRoot,
        Vector3 canonicalLocalPos,
        bool resetTransform = true)
    {
        bool createdPivot = false;
        while (_cellPivots.Count <= index)
        {
            var pivotGo = new GameObject($"CellPivot_{_cellPivots.Count}");
            Transform newPivot = pivotGo.transform;
            newPivot.SetParent(shapeRoot, false);
            _cellPivots.Add(newPivot);
            _cellCanonicalLocalPositions.Add(Vector3.zero);
            if (_cellPivots.Count - 1 == index) createdPivot = true;
        }

        Transform pivot = _cellPivots[index];
        if (pivot == null)
        {
            var pivotGo = new GameObject($"CellPivot_{index}");
            pivot = pivotGo.transform;
            pivot.SetParent(shapeRoot, false);
            _cellPivots[index] = pivot;
            createdPivot = true;
        }

        if (pivot.parent != shapeRoot)
        {
            pivot.SetParent(shapeRoot, false);
        }

        pivot.gameObject.SetActive(true);
        if (resetTransform || createdPivot)
        {
            pivot.DOKill(false);
            pivot.localPosition = canonicalLocalPos;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
        }

        _cellCanonicalLocalPositions[index] = canonicalLocalPos;
        return pivot;
    }

    private void DeactivateUnusedPivots(int activeCount)
    {
        for (int i = activeCount; i < _cellPivots.Count; i++)
        {
            Transform pivot = _cellPivots[i];
            if (pivot == null) continue;

            pivot.DOKill(false);
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            pivot.gameObject.SetActive(false);
        }
    }

    private GameObject SpawnCellUnderPivot(Transform pivot, int variantId, int rotY, string ownerName)
    {
        if (pivot == null || !HasLivePoolService()) return null;

        GameObject prefabToSpawn = _blockService != null ? _blockService.GetCellPrefab(variantId) : null;
        if (prefabToSpawn == null)
        {
            Debug.LogError($"[BlockView] No cell prefab returned from IBlockService for variant {variantId} on {ownerName}");
            return null;
        }

        Quaternion cellRotation = Quaternion.Euler(0f, rotY, 0f);
        GameObject cell = _poolService.SpawnObject(prefabToSpawn, Vector3.zero, cellRotation);
        if (cell == null) return null;

        cell.transform.SetParent(pivot, false);
        cell.transform.localScale = Vector3.one;
        cell.transform.localPosition = Vector3.zero;
        cell.transform.localRotation = cellRotation;
        return cell;
    }

    private void ReleasePooledCell(GameObject cell)
    {
        if (cell == null) return;
        cell.transform.DOKill();
        cell.transform.localScale = Vector3.one;
        cell.transform.localRotation = Quaternion.identity;
        if (HasLivePoolService())
        {
            _poolService.ReturnObjectToPool(cell);
        }
        else
        {
            cell.SetActive(false);
        }
    }

    private void EnsureServices()
    {
        if (!HasLivePoolService())
        {
            _poolService = null;
            ServiceLocator.TryGet<IPoolService>(out _poolService);
        }

        if (_blockService == null || (_blockService is UnityEngine.Object blockObj && blockObj == null))
        {
            _blockService = null;
            ServiceLocator.TryGet<IBlockService>(out _blockService);
        }
    }

    private bool HasLivePoolService()
    {
        if (_poolService == null) return false;
        return !(_poolService is UnityEngine.Object unityObj) || unityObj != null;
    }
}
