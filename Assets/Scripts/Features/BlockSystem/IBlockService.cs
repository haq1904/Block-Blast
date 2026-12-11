using System;
using UnityEngine;

public interface IBlockService
{
    void SpawnBatch(BlockModel[] batch, Vector3[] trayPositions);
    void DespawnAll();
    void DespawnBlock(int slotIndex);
    BlockController GetBlock(int slotIndex);
    bool HasActiveBlocks { get; }

    BlockTypeSO CurrentBlockType { get; }
    BlockTypeDatabaseSO Database { get; }
    event Action<BlockTypeSO> OnBlockTypeChanged;
    void SetBlockType(string typeId);
    void SetBlockType(BlockTypeSO newType);
    GameObject GetCellPrefab(int variantId);
    int GetRandomVariantId();

    bool TryAcquireDragLock(BlockController requester, int pointerId);
    void ReleaseDragLock(BlockController requester);
    bool IsAnyBlockDragging { get; }
    BlockController CurrentDraggingBlock { get; }

    void NotifyDragPositionChanged(BlockController requester, Vector3 dragWorldPos) { }
    bool TryGetCurrentDragWorldPosition(out Vector3 dragWorldPos)
    {
        dragWorldPos = default;
        return false;
    }

    bool IsInteractionLocked => false;
    void AcquireInteractionLock() { }
    void ReleaseInteractionLock() { }
    void ReskinActiveBlocks(BlockModel[] updatedBatch, ThemeTransitionSO transition, Action onCompleted = null) => onCompleted?.Invoke();
    void SpawnBatchWithThemeTransition(BlockModel[] batch, Vector3[] trayPositions, ThemeTransitionSO transition, Action onCompleted = null)
    {
        SpawnBatch(batch, trayPositions);
        onCompleted?.Invoke();
    }
}
