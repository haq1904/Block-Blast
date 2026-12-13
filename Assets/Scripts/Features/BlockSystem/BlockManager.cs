using System;
using UnityEngine;

public class BlockManager : MonoBehaviour, IBlockService
{
    [SerializeField] private BlockController blockPrefab;

    [Header("Block Theme Configuration")]
    [SerializeField] private BlockTypeDatabaseSO blockTypeDatabase;
    [SerializeField] private string defaultBlockTypeId = "wood_crate";

    public BlockTypeSO CurrentBlockType { get; private set; }
    public BlockTypeDatabaseSO Database => blockTypeDatabase;
    public event Action<BlockTypeSO> OnBlockTypeChanged;

    private IPoolService poolService;
    private readonly BlockController[] activeBlocks = new BlockController[3];

    private BlockController currentDraggingBlock;
    private int activePointerId = -1;
    private bool hasCurrentDragWorldPos;
    private Vector3 currentDragWorldPos;
    private int interactionLockCount;

    public bool IsInteractionLocked => interactionLockCount > 0;

    public bool HasActiveBlocks =>
        activeBlocks[0] != null || activeBlocks[1] != null || activeBlocks[2] != null;

    public bool IsAnyBlockDragging => currentDraggingBlock != null;
    public BlockController CurrentDraggingBlock => currentDraggingBlock;

    public bool TryAcquireDragLock(BlockController requester, int pointerId)
    {
        if (requester == null || IsInteractionLocked) return false;

        // Grant lock if no block is currently dragging
        if (currentDraggingBlock == null)
        {
            currentDraggingBlock = requester;
            activePointerId = pointerId;
            return true;
        }

        // Idempotent check for the same block and pointer
        if (currentDraggingBlock == requester && activePointerId == pointerId)
        {
            return true;
        }

        // A different block is already actively dragging -> reject
        return false;
    }

    public void ReleaseDragLock(BlockController requester)
    {
        if (requester == null || currentDraggingBlock == requester)
        {
            currentDraggingBlock = null;
            activePointerId = -1;
            hasCurrentDragWorldPos = false;
            currentDragWorldPos = Vector3.zero;
        }
    }

    public void NotifyDragPositionChanged(BlockController requester, Vector3 dragWorldPos)
    {
        if (requester == null || requester != currentDraggingBlock) return;
        currentDragWorldPos = dragWorldPos;
        hasCurrentDragWorldPos = true;
    }

    public bool TryGetCurrentDragWorldPosition(out Vector3 dragWorldPos)
    {
        if (currentDraggingBlock != null && hasCurrentDragWorldPos)
        {
            dragWorldPos = currentDragWorldPos;
            return true;
        }

        dragWorldPos = Vector3.zero;
        return false;
    }

    public void AcquireInteractionLock()
    {
        interactionLockCount++;
    }

    public void ReleaseInteractionLock()
    {
        if (interactionLockCount > 0)
        {
            interactionLockCount--;
        }
    }

    public void ReskinActiveBlocks(BlockModel[] updatedBatch, ThemeTransitionSO transition, Action onCompleted = null)
    {
        TrayThemeTransitionAnimationSO chosenAnim = transition != null ? transition.ResolveAnimation() : null;
        ReskinActiveBlocksInternal(updatedBatch, transition, chosenAnim, onCompleted);
    }

#if UNITY_EDITOR
    public void EditorReskinActiveBlocks(
        BlockModel[] updatedBatch,
        ThemeTransitionSO transition,
        TrayThemeTransitionAnimationSO animationOverride,
        Action onCompleted = null)
    {
        TrayThemeTransitionAnimationSO chosenAnim = animationOverride != null
            ? animationOverride
            : (transition != null ? transition.ResolveAnimation() : null);
        ReskinActiveBlocksInternal(updatedBatch, transition, chosenAnim, onCompleted);
    }
#endif

    private void ReskinActiveBlocksInternal(
        BlockModel[] updatedBatch,
        ThemeTransitionSO transition,
        TrayThemeTransitionAnimationSO chosenAnim,
        Action onCompleted)
    {
        if (updatedBatch == null)
        {
            onCompleted?.Invoke();
            return;
        }

        int activeCount = 0;
        for (int i = 0; i < 3; i++)
        {
            if (activeBlocks[i] != null && i < updatedBatch.Length && updatedBatch[i] != null)
            {
                activeCount++;
            }
        }

        if (activeCount == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        int remaining = activeCount;
        int orderIndex = 0;
        for (int i = 0; i < 3; i++)
        {
            if (activeBlocks[i] != null && i < updatedBatch.Length && updatedBatch[i] != null)
            {
                activeBlocks[i].ApplyThemeReskin(updatedBatch[i], transition, chosenAnim, orderIndex++, () =>
                {
                    if (--remaining <= 0)
                    {
                        onCompleted?.Invoke();
                    }
                });
            }
        }
    }

    private void Awake()
    {
        InitializeTheme();
        ServiceLocator.Register<IBlockService>(this);
    }

    private void InitializeTheme()
    {
        if (CurrentBlockType == null && blockTypeDatabase != null)
        {
            CurrentBlockType = blockTypeDatabase.GetBlockType(defaultBlockTypeId);
        }
    }

    public void SetBlockType(string typeId)
    {
        if (blockTypeDatabase != null)
        {
            BlockTypeSO type = blockTypeDatabase.GetBlockType(typeId);
            if (type != null)
            {
                SetBlockType(type);
            }
        }
    }

    public void SetBlockType(BlockTypeSO newType)
    {
        if (newType == null || newType == CurrentBlockType) return;
        CurrentBlockType = newType;
        OnBlockTypeChanged?.Invoke(CurrentBlockType);
    }

    public GameObject GetCellPrefab(int variantId)
    {
        if (CurrentBlockType != null)
        {
            return CurrentBlockType.GetPrefab(variantId);
        }
        return null;
    }

    public int GetRandomVariantId()
    {
        if (CurrentBlockType != null && CurrentBlockType.variants != null && CurrentBlockType.variants.Length > 0)
        {
            int idx = UnityEngine.Random.Range(0, CurrentBlockType.variants.Length);
            return CurrentBlockType.variants[idx].variantId;
        }
        return 0;
    }

    private void Start()
    {
        TryResolveLivePoolService(out _);
    }

    private void OnDisable()
    {
        DespawnAll();
    }

    private void OnDestroy()
    {
        DespawnAll();
        ServiceLocator.Unregister<IBlockService>(this);
    }

    private bool TryResolveLivePoolService(out IPoolService livePool)
    {
        if (poolService is UnityEngine.Object cachedObj && cachedObj == null)
        {
            poolService = null;
        }

        if (poolService == null)
        {
            ServiceLocator.TryGet<IPoolService>(out poolService);
            if (poolService is UnityEngine.Object locatedObj && locatedObj == null)
            {
                poolService = null;
            }
        }

        livePool = poolService;
        return livePool != null;
    }

    public void SpawnBatch(BlockModel[] batch, Vector3[] trayPositions)
    {
        if (batch == null || trayPositions == null)
        {
            Debug.LogWarning("[BlockManager] Invalid batch or trayPositions passed to SpawnBatch.");
            return;
        }

        TryResolveLivePoolService(out IPoolService livePool);

        if (blockPrefab == null)
        {
            Debug.LogError("[BlockManager] BlockPrefab is not assigned in the Inspector!");
            return;
        }

        // Clean up any remaining active blocks before spawning a new batch
        DespawnAll();

        for (int i = 0; i < 3; i++)
        {
            if (i < batch.Length && batch[i] != null && i < trayPositions.Length)
            {
                BlockController block = livePool != null
                    ? livePool.SpawnObject(blockPrefab, trayPositions[i], Quaternion.identity)
                    : Instantiate(blockPrefab, trayPositions[i], Quaternion.identity, transform);

                if (block != null)
                {
                    block.Setup(batch[i], trayPositions[i], i, playSpawnEntrance: true);
                    activeBlocks[i] = block;
                }
                else
                {
                    activeBlocks[i] = null;
                }
            }
            else
            {
                activeBlocks[i] = null;
            }
        }
    }

    public void DespawnAll()
    {
        currentDraggingBlock = null;
        activePointerId = -1;
        hasCurrentDragWorldPos = false;
        currentDragWorldPos = Vector3.zero;

        TryResolveLivePoolService(out _);

        for (int i = 0; i < 3; i++)
        {
            DespawnBlock(i);
        }
    }

    public void DespawnBlock(int slotIndex)
    {
        if ((uint)slotIndex >= 3) return;

        BlockController block = activeBlocks[slotIndex];
        activeBlocks[slotIndex] = null;

        if (block != null)
        {
            if (currentDraggingBlock == block)
            {
                ReleaseDragLock(block);
            }

            block.PrepareForPoolReturn();

            if (block.gameObject != null && block.gameObject.activeSelf)
            {
                if (TryResolveLivePoolService(out IPoolService livePool))
                {
                    try
                    {
                        livePool.ReturnObjectToPool(block.gameObject);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[BlockManager] Failed to return block to pool: {ex.Message}. Falling back to Destroy.");
                        Destroy(block.gameObject);
                    }
                }
                else if (block.transform.parent == transform && gameObject.activeInHierarchy)
                {
                    if (Application.isPlaying) Destroy(block.gameObject);
                    else DestroyImmediate(block.gameObject);
                }
                else
                {
                    block.gameObject.SetActive(false);
                }
            }
        }
    }

    public BlockController GetBlock(int slotIndex)
    {
        if ((uint)slotIndex >= 3) return null;
        return activeBlocks[slotIndex];
    }
}
