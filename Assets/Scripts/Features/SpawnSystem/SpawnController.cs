using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpawnController : MonoBehaviour, ISpawnService
{
    [SerializeField] private SpawnConfiguration config;

    private SpawnModel model = new SpawnModel();
    private IGridService cachedGridService;
    private bool pendingLegacyRestart;
    private bool hasDeferredThemeSpawn;

    public SpawnModel Model => model;

    public event Action<BlockModel[], Vector3[]> OnBatchSpawned;
    public event Action OnNoMovesLeft;

    private void Awake()
    {
        model = new SpawnModel();
        ServiceLocator.Register<ISpawnService>(this);
    }

    private IEnumerator Start()
    {
        cachedGridService = ServiceLocator.Get<IGridService>();
        if (cachedGridService != null)
        {
            cachedGridService.OnPlacementResolved += HandlePlacementResolved;
        }

        int initialScore = ServiceLocator.Get<IScoreService>()?.CurrentScore ?? 0;
        OpeningGenerationMode mode = OpeningScenarioSelector.SelectMode(config, UnityEngine.Random.value);
        model.SetGenerationMode(mode);

        if (mode == OpeningGenerationMode.LegacyScenarioChain)
        {
            SpawnBatch(initialScore);
            yield break;
        }

        yield return null; // allow GridView and BlockManager Start subscriptions/setup

        if (!TryInitializeOpeningBoard())
        {
            model.SetGenerationMode(OpeningGenerationMode.LegacyScenarioChain);
        }

        SpawnBatch(initialScore);
    }

    private void OnDestroy()
    {
        if (cachedGridService != null)
        {
            cachedGridService.OnPlacementResolved -= HandlePlacementResolved;
        }
        ServiceLocator.Unregister<ISpawnService>();
    }

    private bool TryInitializeOpeningBoard()
    {
        if (config == null || config.openingScenarioDatabase == null) return false;
        if (!OpeningScenarioSelector.TrySelectScenario(config.openingScenarioDatabase, out var selection))
        {
            return false;
        }

        List<Vector2Int> cellCoords = selection.GetOccupiedCells();
        if (cellCoords == null || cellCoords.Count == 0) return false;

        var blockService = ServiceLocator.Get<IBlockService>();
        BlockTypeSO theme = blockService?.CurrentBlockType;

        var placementCells = new List<CellPlacementData>(cellCoords.Count);
        for (int i = 0; i < cellCoords.Count; i++)
        {
            int variant = blockService != null ? blockService.GetRandomVariantId() : 0;
            int rotationY = (theme != null && theme.randomCellRotationY) ? UnityEngine.Random.Range(0, 4) * 90 : 0;
            string typeId = theme != null ? theme.typeId : "";
            placementCells.Add(new CellPlacementData(cellCoords[i], typeId, variant, rotationY));
        }

        if (cachedGridService == null)
        {
            cachedGridService = ServiceLocator.Get<IGridService>();
            if (cachedGridService != null)
            {
                cachedGridService.OnPlacementResolved -= HandlePlacementResolved;
                cachedGridService.OnPlacementResolved += HandlePlacementResolved;
            }
        }

        if (cachedGridService == null) return false;
        return cachedGridService.TryInitializeBoard(placementCells);
    }

    private void HandlePlacementResolved(int tilesPlaced, int linesCleared, bool isAllClear)
    {
        if (isAllClear && model.GenerationMode == OpeningGenerationMode.IntelligentOnly)
        {
            pendingLegacyRestart = true;
        }
    }

    public void SpawnBatch(int score)
    {
        ShapeDatabase db = config != null ? config.shapeDatabase : null;
        IGridService gridService = cachedGridService ?? ServiceLocator.Get<IGridService>();

        BlockModel[] newBatch = model.GenerationMode == OpeningGenerationMode.IntelligentOnly
            ? BlockSpawnGenerator.GenerateIntelligentBatch(db, gridService, config, score)
            : BlockSpawnGenerator.GenerateBatch(score, gridService, db, config, model);

        var blockService = ServiceLocator.Get<IBlockService>();
        if (blockService != null && blockService.CurrentBlockType != null)
        {
            BlockSpawnGenerator.AssignThemeVariants(newBatch, blockService.CurrentBlockType);
        }

        // Update model
        model.SetBatch(newBatch);

        // Inter-system bridging: spawn blocks via IBlockService
        if (blockService != null)
        {
            blockService.SpawnBatch(model.CurrentBatch, model.TrayPositions);
        }

        // Notify View
        OnBatchSpawned?.Invoke(model.CurrentBatch, model.TrayPositions);

        // Check for immediate game over condition
        CheckGameOver();
    }

    public bool TryReviveWithPlayableBatch()
    {
        IGridService gridService = cachedGridService ?? ServiceLocator.Get<IGridService>();
        if (gridService == null) return false;

        ShapeDatabase db = config != null ? config.shapeDatabase : null;
        int currentScore = ServiceLocator.TryGet<IScoreService>(out var scoreService) ? scoreService.CurrentScore : 0;

        BlockModel[] newBatch = BlockSpawnGenerator.GenerateBatch(currentScore, gridService, db, config);
        if (newBatch == null || newBatch.Length < 3) return false;

        bool canPlaceAny = false;
        for (int i = 0; i < newBatch.Length; i++)
        {
            if (newBatch[i] != null && BlockSpawnGenerator.CanPlaceBlockAnywhere(newBatch[i], gridService))
            {
                canPlaceAny = true;
                break;
            }
        }

        if (!canPlaceAny)
        {
            Debug.LogWarning("[SpawnController] Revive batch verification failed: no legal moves.");
            return false;
        }

        ServiceLocator.TryGet<IBlockService>(out var blockService);
        if (blockService != null)
        {
            blockService.DespawnAll();
            if (blockService.CurrentBlockType != null)
            {
                BlockSpawnGenerator.AssignThemeVariants(newBatch, blockService.CurrentBlockType);
            }
        }

        model.SetBatch(newBatch);

        if (blockService != null)
        {
            blockService.SpawnBatch(model.CurrentBatch, model.TrayPositions);
        }

        OnBatchSpawned?.Invoke(model.CurrentBatch, model.TrayPositions);
        return true;
    }

    public void MarkSlotEmpty(int slotIndex)
    {
        model.MarkSlotEmpty(slotIndex);

        bool isThemeRotationPending = ServiceLocator.TryGet<IThemeRotationService>(out var themeService) &&
                                      themeService != null &&
                                      themeService.IsRotationPending;

        if (pendingLegacyRestart || model.IsTrayEmpty())
        {
            if (isThemeRotationPending)
            {
                hasDeferredThemeSpawn = true;
                themeService.CommitPendingAfterPlacement();
                return;
            }

            if (pendingLegacyRestart)
            {
                pendingLegacyRestart = false;
                model.SetGenerationMode(OpeningGenerationMode.LegacyScenarioChain);
                model.ResetScenario();
            }

            int currentScore = ServiceLocator.Get<IScoreService>()?.CurrentScore ?? 0;
            SpawnBatch(currentScore);
        }
        else
        {
            if (isThemeRotationPending)
            {
                themeService.CommitPendingAfterPlacement();
                return;
            }

            // Check if remaining tray blocks can still be placed
            CheckGameOver();
        }
    }

    public void ApplyNewThemeToTray(BlockTypeSO newTheme, ThemeTransitionSO transition, Action onCompleted = null)
    {
        if (newTheme == null)
        {
            onCompleted?.Invoke();
            return;
        }

        ServiceLocator.TryGet<IBlockService>(out var blockService);

        if (hasDeferredThemeSpawn)
        {
            hasDeferredThemeSpawn = false;
            if (pendingLegacyRestart)
            {
                pendingLegacyRestart = false;
                model.SetGenerationMode(OpeningGenerationMode.LegacyScenarioChain);
                model.ResetScenario();
            }

            int score = ServiceLocator.Get<IScoreService>()?.CurrentScore ?? 0;
            ShapeDatabase db = config != null ? config.shapeDatabase : null;
            IGridService gridService = cachedGridService ?? ServiceLocator.Get<IGridService>();

            BlockModel[] newBatch = model.GenerationMode == OpeningGenerationMode.IntelligentOnly
                ? BlockSpawnGenerator.GenerateIntelligentBatch(db, gridService, config, score)
                : BlockSpawnGenerator.GenerateBatch(score, gridService, db, config, model);

            BlockSpawnGenerator.AssignThemeVariants(newBatch, newTheme);
            model.SetBatch(newBatch);

            if (blockService != null)
            {
                blockService.SpawnBatch(model.CurrentBatch, model.TrayPositions);
            }
            onCompleted?.Invoke();

            OnBatchSpawned?.Invoke(model.CurrentBatch, model.TrayPositions);
            CheckGameOver();
            return;
        }

        BlockSpawnGenerator.AssignThemeVariants(model.CurrentBatch, newTheme);
        if (blockService != null)
        {
            blockService.ReskinActiveBlocks(model.CurrentBatch, transition, onCompleted);
        }
        else
        {
            onCompleted?.Invoke();
        }

        CheckGameOver();
    }

#if UNITY_EDITOR
    public void EditorApplyNewThemeToTray(
        BlockTypeSO newTheme,
        ThemeTransitionSO transition,
        TrayThemeTransitionAnimationSO animationOverride,
        Action onCompleted = null)
    {
        if (newTheme == null)
        {
            onCompleted?.Invoke();
            return;
        }

        ServiceLocator.TryGet<IBlockService>(out var blockService);
        if (blockService is BlockManager manager && manager.HasActiveBlocks)
        {
            BlockSpawnGenerator.AssignThemeVariants(model.CurrentBatch, newTheme);
            manager.EditorReskinActiveBlocks(model.CurrentBatch, transition, animationOverride, onCompleted);
            CheckGameOver();
            return;
        }

        ApplyNewThemeToTray(newTheme, transition, onCompleted);
    }
#endif

    private void CheckGameOver()
    {
        IGridService gridService = cachedGridService ?? ServiceLocator.Get<IGridService>();
        if (gridService == null) return;

        bool canPlaceAny = false;
        for (int i = 0; i < 3; i++)
        {
            if (!model.IsSlotEmpty[i] && model.CurrentBatch[i] != null)
            {
                if (BlockSpawnGenerator.CanPlaceBlockAnywhere(model.CurrentBatch[i], gridService))
                {
                    canPlaceAny = true;
                    break;
                }
            }
        }

        if (!canPlaceAny)
        {
            OnNoMovesLeft?.Invoke();
            Debug.Log("[SpawnController] Game over: No valid moves left.");
        }
    }
}
