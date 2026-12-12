using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class GridView : MonoBehaviour
{
    private GameObject[,] visualGrid = new GameObject[8, 8];

    private struct RendererMatBackup { public Renderer renderer; public Material originalMaterial; }
    private class ShadowInstance { public GameObject gameObject; public List<RendererMatBackup> materialBackups = new List<RendererMatBackup>(); }
    private struct AnimatingCell { public GameObject gameObject; public Vector2Int gridPos; public Quaternion originalRotation; }
    private struct ClearingBlock
    {
        public GameObject gameObject;
        public Vector2Int gridPos;
        public Vector3 canonicalPos;
        public Quaternion canonicalRotation;
        public ClearAnimationSO clearAnimation;
    }

    private List<ShadowInstance> activeShadows = new List<ShadowInstance>();
    private List<AnimatingCell> activePreClearCells = new List<AnimatingCell>();
    private List<ClearingBlock> activeClearingBlocks = new List<ClearingBlock>();
    private PreClearAnimationSO currentActivePreClearAnimation;
    private Vector3 lastPlacedWorldCenter = Vector3.zero;
    public event Action<int, Vector3> OnLineClearPresentationStarted;

#if UNITY_EDITOR
    public void TriggerLineClearPresentationForTest(int lines, Vector3 origin) => OnLineClearPresentationStarted?.Invoke(lines, origin);
#endif

    // Cache to prevent restarting animations/shadows when dragging within the same grid cell
    private List<Vector2Int> lastShadowPositions = new List<Vector2Int>();
    private List<int> lastPreviewRows = new List<int>();
    private List<int> lastPreviewCols = new List<int>();

    private IGridService gridService;
    private IPoolService poolService;
    private IBlockService blockService;
    private ISoundFXService soundService;
    private GridIdleAnimator idleAnimator;
    private Camera mainCamera;

    [Header("Line Clear Timing")]
    [Tooltip("Delay in seconds after block placement before full lines explode, ensuring player sees the block placed.")]
    [SerializeField] private float lineClearDelay = 0.20f;

    private Tween lineClearDelayTween;
    private readonly GridClearPresentationTracker clearTracker = new GridClearPresentationTracker();

    private void Start()
    {
        mainCamera = Camera.main;
        gridService = ServiceLocator.Get<IGridService>();
        poolService = ServiceLocator.Get<IPoolService>();
        blockService = ServiceLocator.Get<IBlockService>();
        ServiceLocator.TryGet<ISoundFXService>(out soundService);
        idleAnimator = GetComponent<GridIdleAnimator>() ?? gameObject.AddComponent<GridIdleAnimator>();
        idleAnimator.Initialize(gridService, blockService);
        clearTracker.AllClearVisualsCompleted += HandleAllClearVisualsCompleted;

        if (gridService != null)
        {
            gridService.OnPreviewStateChanged += HandlePreview;
            gridService.OnBlockPlaced += HandleBlockPlaced;
            gridService.OnLinesCleared += HandleLinesCleared;
            gridService.OnPreviewLinesToClear += HandlePreviewLinesToClear;
            gridService.OnBoardInitialized += HandleBoardInitialized;
        }
    }

    private void CleanupTransientVisuals()
    {
        lineClearDelayTween?.Kill();
        lineClearDelayTween = null;
        ClearActiveShadows();
        CancelCurrentPreClearEffects();
        ClearActiveClearingBlocks();
        idleAnimator?.ResetAll();
        lastShadowPositions.Clear();
        lastPreviewRows.Clear();
        lastPreviewCols.Clear();
    }

    private void OnDisable() => CleanupTransientVisuals();

    private void OnDestroy()
    {
        if (gridService != null)
        {
            gridService.OnPreviewStateChanged -= HandlePreview;
            gridService.OnBlockPlaced -= HandleBlockPlaced;
            gridService.OnLinesCleared -= HandleLinesCleared;
            gridService.OnPreviewLinesToClear -= HandlePreviewLinesToClear;
            gridService.OnBoardInitialized -= HandleBoardInitialized;
        }
        clearTracker.AllClearVisualsCompleted -= HandleAllClearVisualsCompleted;
        CleanupTransientVisuals();
    }

    private void HandleAllClearVisualsCompleted() => gridService?.NotifyClearVisualsCompleted();

    private void HandlePreview(bool isValid, List<CellPlacementData> positions)
    {
        if (!isValid || positions == null || positions.Count == 0)
        {
            if (activeShadows.Count > 0)
            {
                ClearActiveShadows();
                lastShadowPositions.Clear();
            }
            return;
        }

        // If shadow positions are identical to currently active shadows, skip recreating
        if (ArePositionsEqual(lastShadowPositions, positions))
        {
            return;
        }

        lastShadowPositions.Clear();
        idleAnimator?.NotifyPlayerActivity();
        for (int i = 0; i < positions.Count; i++)
        {
            lastShadowPositions.Add(positions[i].gridPos);
        }

        ClearActiveShadows();

        var theme = blockService?.CurrentBlockType;
        Material shadowMat = theme != null ? theme.shadowMaterial : null;

        foreach (var cell in positions)
        {
            Vector3 worldPos = gridService.GetWorldPositionFromGrid(cell.gridPos);

            GameObject prefabToSpawn = blockService != null ? blockService.GetCellPrefab(cell.variantIndex) : null;
            if (prefabToSpawn == null) continue;

            Quaternion cellRot = Quaternion.Euler(0f, cell.rotationY, 0f);
            GameObject shadowObj = poolService.SpawnObject(prefabToSpawn, worldPos, cellRot);
            shadowObj.transform.rotation = cellRot;
            var shadowInstance = new ShadowInstance { gameObject = shadowObj };

            if (shadowMat != null)
            {
                var renderers = shadowObj.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    shadowInstance.materialBackups.Add(new RendererMatBackup
                    {
                        renderer = r,
                        originalMaterial = r.sharedMaterial
                    });
                    r.sharedMaterial = shadowMat;
                }
            }

            activeShadows.Add(shadowInstance);
        }
    }

    private void ClearActiveShadows()
    {
        if (poolService == null) return;

        for (int i = 0; i < activeShadows.Count; i++)
        {
            var shadow = activeShadows[i];
            if (shadow.gameObject != null)
            {
                for (int j = 0; j < shadow.materialBackups.Count; j++)
                {
                    var backup = shadow.materialBackups[j];
                    if (backup.renderer != null && backup.originalMaterial != null)
                    {
                        backup.renderer.sharedMaterial = backup.originalMaterial;
                    }
                }

                shadow.gameObject.transform.DOKill();
                shadow.gameObject.transform.localScale = Vector3.one;
                shadow.gameObject.transform.localRotation = Quaternion.identity;
                if (shadow.gameObject.activeSelf)
                {
                    poolService.ReturnObjectToPool(shadow.gameObject);
                }
            }
        }
        activeShadows.Clear();
    }

    private void HandlePreviewLinesToClear(List<int> rows, List<int> cols)
    {
        // If the candidate rows and cols are identical to what is already animating, keep running
        if (AreListsEqual(lastPreviewRows, rows) && AreListsEqual(lastPreviewCols, cols))
        {
            return;
        }

        lastPreviewRows = rows != null ? new List<int>(rows) : new List<int>();
        lastPreviewCols = cols != null ? new List<int>(cols) : new List<int>();

        CancelCurrentPreClearEffects();

        bool hasLines = (rows != null && rows.Count > 0) || (cols != null && cols.Count > 0);
        if (!hasLines) return;

        var theme = blockService?.CurrentBlockType;
        var effect = theme?.GetPreClearAnimation();
        if (effect == null) return;
        currentActivePreClearAnimation = effect;

        Dictionary<GameObject, Vector2Int> affectedBlocks = new Dictionary<GameObject, Vector2Int>();
        CollectPreviewBlocks(rows, isRow: true, affectedBlocks);
        CollectPreviewBlocks(cols, isRow: false, affectedBlocks);

        Vector3 previewCenterWorld = (lastShadowPositions != null && lastShadowPositions.Count > 0 && gridService != null)
            ? gridService.GetWorldCenter(lastShadowPositions)
            : Vector3.zero;

        foreach (var kvp in affectedBlocks)
        {
            GameObject block = kvp.Key;
            Vector2Int gridPos = kvp.Value;
            idleAnimator?.SetPreClearLocked(gridPos, true);
            Vector3 canonicalPos = gridService != null 
                ? gridService.GetWorldPositionFromGrid(gridPos) 
                : block.transform.position;

            Quaternion currentRotation = block.transform.rotation;

            // Clean hand-off: Kill any active placement or movement tween and force to canonical state
            block.transform.DOKill();
            block.transform.position = canonicalPos;
            block.transform.rotation = currentRotation;
            block.transform.localScale = Vector3.one;

            activePreClearCells.Add(new AnimatingCell
            {
                gameObject = block,
                gridPos = gridPos,
                originalRotation = currentRotation
            });

            effect.Apply(block.transform, previewCenterWorld);
        }
    }

    private void CancelCurrentPreClearEffects()
    {
        if (activePreClearCells.Count == 0) return;

        var effect = currentActivePreClearAnimation;

        for (int i = 0; i < activePreClearCells.Count; i++)
        {
            var anim = activePreClearCells[i];
            if (anim.gameObject != null)
            {
                Vector3 canonicalPos = gridService != null 
                    ? gridService.GetWorldPositionFromGrid(anim.gridPos) 
                    : anim.gameObject.transform.position;

                if (effect != null)
                {
                    effect.Cancel(anim.gameObject.transform, canonicalPos, anim.originalRotation);
                }

                // Explicit safety net: ensure transform is 100% canonical after cancel
                anim.gameObject.transform.DOKill();
                anim.gameObject.transform.position = canonicalPos;
                anim.gameObject.transform.rotation = anim.originalRotation;
                anim.gameObject.transform.localScale = Vector3.one;
                idleAnimator?.SetPreClearLocked(anim.gridPos, false);
            }
        }
        activePreClearCells.Clear();
        currentActivePreClearAnimation = null;
    }

    private void CollectPreviewBlocks(List<int> lineIndices, bool isRow, Dictionary<GameObject, Vector2Int> target)
    {
        if (lineIndices == null) return;
        for (int i = 0; i < lineIndices.Count; i++)
        {
            int fixedIndex = lineIndices[i];
            if (fixedIndex < 0 || fixedIndex >= 8) continue;
            for (int step = 0; step < 8; step++)
            {
                int col = isRow ? step : fixedIndex;
                int row = isRow ? fixedIndex : step;
                GameObject block = visualGrid[col, row];
                if (block != null && !target.ContainsKey(block))
                {
                    target.Add(block, new Vector2Int(col, row));
                }
            }
        }
    }

    private void HandleBoardInitialized(List<CellPlacementData> positions)
    {
        RenderBlocks(positions, isInitialBoard: true);
    }

    private void HandleBlockPlaced(List<CellPlacementData> positions)
    {
        RenderBlocks(positions, isInitialBoard: false);
    }

    private void RenderBlocks(List<CellPlacementData> positions, bool isInitialBoard)
    {
        if (positions == null || gridService == null) return;

        if (!isInitialBoard)
        {
            lastShadowPositions.Clear();
            lastPreviewRows.Clear();
            lastPreviewCols.Clear();
            CancelCurrentPreClearEffects();
        }

        var theme = blockService?.CurrentBlockType;
        if (isInitialBoard) idleAnimator?.ResetAll();
        else idleAnimator?.NotifyPlayerActivity();
        idleAnimator?.SetProfile(theme?.boardIdleProfile);

        PlacementAnimationSO activePlacementAnimation = (!isInitialBoard && theme != null)
            ? theme.GetPlacementAnimation()
            : null;
        List<Vector3> cellWorldPositions = !isInitialBoard ? new List<Vector3>(positions.Count) : null;
        Vector3 worldCenterSum = Vector3.zero;

        foreach (var cell in positions)
        {
            Vector3 worldPos = gridService.GetWorldPositionFromGrid(cell.gridPos);
            if (!isInitialBoard)
            {
                cellWorldPositions.Add(worldPos);
                worldCenterSum += worldPos;
            }

            GameObject prefabToSpawn = blockService != null ? blockService.GetCellPrefab(cell.variantIndex) : null;
            if (prefabToSpawn != null && poolService != null)
            {
                Quaternion cellRot = Quaternion.Euler(0f, cell.rotationY, 0f);
                GameObject block = poolService.SpawnObject(prefabToSpawn, worldPos, cellRot);
                block.transform.rotation = cellRot;
                visualGrid[cell.gridPos.x, cell.gridPos.y] = block;
                idleAnimator?.RegisterCell(cell.gridPos, block, isInitialBoard);
                activePlacementAnimation?.Apply(block.transform);
            }
        }

        if (!isInitialBoard)
        {
            if (positions.Count > 0)
            {
                lastPlacedWorldCenter = worldCenterSum / positions.Count;
            }

            if (theme != null && theme.placementVFX != null && poolService != null)
            {
                List<PlacementEdgeData> edges = gridService.GetExposedEdges(positions);
                theme.placementVFX.Play(edges, cellWorldPositions, poolService);
            }

            if (soundService != null && theme != null)
            {
                soundService.PlaySound(theme.placeSound);
            }
        }
    }

    private void HandleLinesCleared(List<int> rows, List<int> cols, List<Vector3> comboPositions)
    {
        lastPreviewRows.Clear();
        lastPreviewCols.Clear();

        var cachedRows = rows != null ? new List<int>(rows) : null;
        var cachedCols = cols != null ? new List<int>(cols) : null;
        var cachedCombos = comboPositions != null ? new List<Vector3>(comboPositions) : null;
        BlockTypeSO capturedTheme = blockService?.CurrentBlockType;
        lineClearDelayTween?.Kill();

        if (lineClearDelay > 0f)
        {
            clearTracker.BeginDelay();
            lineClearDelayTween = DOVirtual.DelayedCall(lineClearDelay, () =>
            {
                ExecuteLinesCleared(cachedRows, cachedCols, cachedCombos, capturedTheme);
                lineClearDelayTween = null;
                clearTracker.EndDelay();
            }).SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }
        else
        {
            ExecuteLinesCleared(cachedRows, cachedCols, cachedCombos, capturedTheme);
        }
    }

    private void ExecuteLinesCleared(List<int> rows, List<int> cols, List<Vector3> comboPositions, BlockTypeSO capturedTheme = null)
    {
        clearTracker.BeginWaveDispatch();
        int totalLines = (rows?.Count ?? 0) + (cols?.Count ?? 0);
        OnLineClearPresentationStarted?.Invoke(totalLines, ResolveClearFeedbackOrigin(comboPositions));

        var theme = capturedTheme != null ? capturedTheme : blockService?.CurrentBlockType;
        bool hasRows = rows != null && rows.Count > 0;
        bool hasCols = cols != null && cols.Count > 0;
        ResolvedClearFeedback rowFeedback = default;
        ResolvedClearFeedback colFeedback = default;
        theme?.ResolveClearMoveFeedback(hasRows, hasCols, out rowFeedback, out colFeedback);

        if (hasRows)
        {
            foreach (int row in rows)
            {
                if (row < 0 || row >= 8) continue;
                List<ClearCellItem> rowCells = new List<ClearCellItem>(8);
                for (int col = 0; col < 8; col++)
                {
                    TryQueueCellItem(col, row, col, 8, rowCells, rowFeedback.Animation);
                }
                PlayClearedLine(rowCells, rowFeedback);
            }
        }

        if (hasCols)
        {
            foreach (int col in cols)
            {
                if (col < 0 || col >= 8) continue;
                List<ClearCellItem> colCells = new List<ClearCellItem>(8);
                for (int row = 0; row < 8; row++)
                {
                    TryQueueCellItem(col, row, row, 8, colCells, colFeedback.Animation);
                }
                PlayClearedLine(colCells, colFeedback);
            }
        }

        if (soundService != null && theme != null)
        {
            soundService.PlaySound(theme.clearSound);
        }
        clearTracker.EndWaveDispatch();
    }

    private void PlayClearedLine(List<ClearCellItem> lineCells, ResolvedClearFeedback feedback)
    {
        feedback.Stagger?.Play(
            lineCells: lineCells,
            clearAnimation: feedback.Animation,
            sweeperOverride: feedback.Sweeper,
            propPrefabOverride: feedback.PropPrefab,
            poolService: poolService,
            onCellGameplayReleased: ReleaseCellForPlacement,
            onCellVisualCompleted: CompleteCellVisual,
            viewCamera: mainCamera,
            onSweeperStarted: clearTracker.RegisterSweeper,
            onSweeperCompleted: clearTracker.CompleteSweeper);
    }

    private void TryQueueCellItem(int col, int row, int indexInLine, int totalInLine, List<ClearCellItem> list, ClearAnimationSO clearAnimation)
    {
        Vector2Int gridPos = new Vector2Int(col, row);
        Vector3 canonicalPos = gridService != null 
            ? gridService.GetWorldPositionFromGrid(gridPos) 
            : new Vector3(col, -1, row);

        GameObject block = visualGrid[col, row];
        Quaternion originalRot = Quaternion.identity;
        if (block != null)
        {
            idleAnimator?.UnregisterCell(gridPos);
            originalRot = block.transform.rotation;
            visualGrid[col, row] = null;

            for (int i = activePreClearCells.Count - 1; i >= 0; i--)
            {
                if (activePreClearCells[i].gameObject == block)
                {
                    activePreClearCells.RemoveAt(i);
                    break;
                }
            }

            block.transform.DOKill();
            block.transform.position = canonicalPos;
            block.transform.rotation = originalRot;
            block.transform.localScale = Vector3.one;

            activeClearingBlocks.Add(new ClearingBlock
            {
                gameObject = block,
                gridPos = gridPos,
                canonicalPos = canonicalPos,
                canonicalRotation = originalRot,
                clearAnimation = clearAnimation
            });
            clearTracker.RegisterCell();
        }

        list.Add(new ClearCellItem
        {
            gameObject = block,
            transform = block != null ? block.transform : null,
            gridPos = gridPos,
            canonicalPos = canonicalPos,
            canonicalRotation = originalRot,
            indexInLine = indexInLine,
            totalInLine = totalInLine
        });
    }

    private void ReleaseCellForPlacement(Vector2Int gridPos)
    {
        gridService?.ReleaseClearingCell(gridPos);
    }

    private void CompleteCellVisual(Vector2Int gridPos)
    {
        for (int i = activeClearingBlocks.Count - 1; i >= 0; i--)
        {
            if (activeClearingBlocks[i].gridPos == gridPos)
            {
                activeClearingBlocks.RemoveAt(i);
                clearTracker.CompleteCell();
                break;
            }
        }
    }

    private void ClearActiveClearingBlocks()
    {
        for (int i = activeClearingBlocks.Count - 1; i >= 0; i--)
        {
            var entry = activeClearingBlocks[i];
            if (entry.gameObject != null)
            {
                if (entry.clearAnimation != null)
                {
                    entry.clearAnimation.Cancel(entry.gameObject.transform, entry.canonicalPos, entry.canonicalRotation);
                }
                else
                {
                    entry.gameObject.transform.DOKill();
                    entry.gameObject.transform.position = entry.canonicalPos;
                    entry.gameObject.transform.rotation = entry.canonicalRotation;
                    entry.gameObject.transform.localScale = Vector3.one;
                }

                if (poolService != null && entry.gameObject.activeSelf)
                {
                    poolService.ReturnObjectToPool(entry.gameObject);
                }
            }
        }
        activeClearingBlocks.Clear();
        clearTracker.ClearActiveVisuals();
        gridService?.ReleaseAllClearingCells();
    }

    private static bool AreListsEqual(List<int> a, List<int> b)
    {
        if (a == null && b == null) return true;
        if (a == null || b == null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }

    private static bool ArePositionsEqual(List<Vector2Int> cached, List<CellPlacementData> current)
    {
        if (cached == null && current == null) return true;
        if (cached == null || current == null || cached.Count != current.Count) return false;
        for (int i = 0; i < cached.Count; i++)
        {
            if (cached[i] != current[i].gridPos) return false;
        }
        return true;
    }

    private Vector3 ResolveClearFeedbackOrigin(List<Vector3> comboPositions)
    {
        if (comboPositions != null && comboPositions.Count > 0)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < comboPositions.Count; i++) sum += comboPositions[i];
            return sum / comboPositions.Count;
        }
        return lastPlacedWorldCenter != Vector3.zero ? lastPlacedWorldCenter : transform.position;
    }
}
