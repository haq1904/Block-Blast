using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class BlockController : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private BlockModel model;
    private IGridService gridService;
    private IBlockService blockService;
    private Camera mainCamera;

    // Original tray position to return to if drop fails
    private Vector3 trayPosition;
    private int slotIndex;

    private IPoolService poolService;
    private Vector2Int lastOriginGridPos = new Vector2Int(int.MinValue, int.MinValue);
    private bool wasAllInBounds = false;

    // Pure C# events for View communication (Tier 1 Event standard)
    public event Action<List<(int x, int y)>, Vector2, int[], int[]> OnShapeAssigned;
    public event Action<Vector3> OnTrayPositionSet;
    public event Action<Vector3> OnDragPositionUpdated;
    public event Action<Vector3> OnDragVelocityUpdated;
    public event Action OnDragStarted;
    public event Action<Vector3> OnBlockLiftRequested;
    public event Action<Vector3, Action> OnBlockPlaceSlideRequested;
    public event Action<bool> OnDragEnded;
    public event Action OnBlockReset;
    public event Action<int, Vector3, Action> OnSpawnEntranceRequested;
    public event Action<List<(int x, int y)>, Vector2, int[], int[]> OnCellsRebuilt;
    public event Action<int, List<(int x, int y)>, Vector2, int[], int[]> OnSingleCellRebuilt;
    public event Action<ThemeTransitionSO, TrayThemeTransitionAnimationSO, int, Vector3, Action<int>, Action, Action> OnThemeReskinRequested;

    private Vector2 CenterOffset => model != null ? model.CenterOffset : Vector2.zero;

    private bool isDragging;
    private int activePointerId = -1;
    private Vector3 lastDragPosition;
    private bool isInteractionEnabled;

    public bool IsInteractionEnabled => isInteractionEnabled;

    private void Awake()
    {
        mainCamera = Camera.main;
        ResolveGridService();
        ResolvePoolService();
        ResolveBlockService();
    }

    private static bool IsLiveService<T>(T service) where T : class
    {
        return service != null && (!(service is UnityEngine.Object unityObj) || unityObj != null);
    }

    private IGridService ResolveGridService()
    {
        if (!IsLiveService(gridService))
        {
            gridService = null;
            ServiceLocator.TryGet<IGridService>(out gridService);
        }

        return IsLiveService(gridService) ? gridService : null;
    }

    private IBlockService ResolveBlockService()
    {
        if (!IsLiveService(blockService))
        {
            blockService = null;
            ServiceLocator.TryGet<IBlockService>(out blockService);
        }

        return IsLiveService(blockService) ? blockService : null;
    }

    private IPoolService ResolvePoolService()
    {
        if (!IsLiveService(poolService))
        {
            poolService = null;
            ServiceLocator.TryGet<IPoolService>(out poolService);
        }

        return IsLiveService(poolService) ? poolService : null;
    }

    private void OnEnable()
    {
        mainCamera = Camera.main;
        IGridService liveGrid = ResolveGridService();
        if (liveGrid != null)
        {
            liveGrid.OnCellReleased -= HandleCellReleased;
            liveGrid.OnCellReleased += HandleCellReleased;
        }

        ResolveBlockService();
        ResolvePoolService();
    }

    private void Update()
    {
        if (isDragging)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 displacement = transform.position - lastDragPosition;
            Vector3 velocity = displacement / dt;
            lastDragPosition = transform.position;
            OnDragVelocityUpdated?.Invoke(velocity);
        }
    }

    private void OnDisable()
    {
        if (IsLiveService(gridService))
        {
            gridService.OnCellReleased -= HandleCellReleased;
        }

        ResolveBlockService()?.ReleaseDragLock(this);

        if (isDragging)
        {
            isDragging = false;
            activePointerId = -1;
            OnDragEnded?.Invoke(false);
        }

        isInteractionEnabled = false;
        gridService = null;
        blockService = null;
        mainCamera = null;
    }

    public void PrepareForPoolReturn()
    {
        isInteractionEnabled = false;
        isDragging = false;
        activePointerId = -1;
        lastOriginGridPos = new Vector2Int(int.MinValue, int.MinValue);
        wasAllInBounds = false;
        model = null;

        ResolveBlockService()?.ReleaseDragLock(this);
        OnBlockReset?.Invoke();
    }

    private void HandleCellReleased(Vector2Int releasedPos)
    {
        IGridService activeGridService = ResolveGridService();
        if (!isDragging || activeGridService == null) return;

        if (lastOriginGridPos.x != int.MinValue && lastOriginGridPos.y != int.MinValue)
        {
            List<CellPlacementData> placementData = GetCellPlacementData(lastOriginGridPos, out bool allInBounds);
            if (allInBounds)
            {
                activeGridService.RequestPreview(placementData);
            }
            else
            {
                activeGridService.RequestPreview(new List<CellPlacementData>());
            }
        }
    }

    public void Setup(BlockModel newModel, Vector3 trayPos, int slotId, bool playSpawnEntrance = false)
    {
        if (mainCamera == null) mainCamera = Camera.main;
        IGridService liveGrid = ResolveGridService();
        if (liveGrid != null && isActiveAndEnabled)
        {
            liveGrid.OnCellReleased -= HandleCellReleased;
            liveGrid.OnCellReleased += HandleCellReleased;
        }
        ResolveBlockService();
        ResolvePoolService();

        model = newModel;
        trayPosition = trayPos;
        slotIndex = slotId;
        isDragging = false;
        activePointerId = -1;
        isInteractionEnabled = !playSpawnEntrance;

        OnTrayPositionSet?.Invoke(trayPosition);
        OnShapeAssigned?.Invoke(model.ShapeOffsets, model.CenterOffset, model.VariantIds, model.RotationsY);

        if (!playSpawnEntrance)
        {
            return;
        }

        Action<int, Vector3, Action> handler = OnSpawnEntranceRequested;
        if (handler == null)
        {
            EnableInteraction();
            return;
        }

        handler.Invoke(slotIndex, trayPosition, EnableInteraction);
    }

    public void ApplyThemeReskin(
        BlockModel newModel,
        ThemeTransitionSO transition,
        TrayThemeTransitionAnimationSO animation,
        int orderIndex,
        Action onComplete)
    {
        if (newModel == null)
        {
            onComplete?.Invoke();
            return;
        }

        model = newModel;
        isInteractionEnabled = false;

        Action<int> swapSingleCell = cellIndex =>
            OnSingleCellRebuilt?.Invoke(cellIndex, model.ShapeOffsets, model.CenterOffset, model.VariantIds, model.RotationsY);
        Action swapAllCells = () =>
            OnCellsRebuilt?.Invoke(model.ShapeOffsets, model.CenterOffset, model.VariantIds, model.RotationsY);
        Action finishReskin = () =>
        {
            EnableInteraction();
            onComplete?.Invoke();
        };

        var handler = OnThemeReskinRequested;
        if (transition == null || handler == null)
        {
            swapAllCells();
            finishReskin();
            return;
        }

        handler.Invoke(transition, animation, orderIndex, trayPosition, swapSingleCell, swapAllCells, finishReskin);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!isInteractionEnabled)
        {
            return;
        }

        IBlockService activeBlockService = ResolveBlockService();
        if (activeBlockService != null && (activeBlockService.IsInteractionLocked || !activeBlockService.TryAcquireDragLock(this, eventData.pointerId)))
        {
            // Another block is already actively dragging -> reject this drag attempt
            return;
        }

        activePointerId = eventData.pointerId;
        lastOriginGridPos = new Vector2Int(int.MinValue, int.MinValue);
        wasAllInBounds = false;

        // On initial touch: slide up to height y=1 and advance z+2
        Vector3 targetLiftPos = new Vector3(trayPosition.x, 1f, trayPosition.z + 2f);
        isDragging = true;
        lastDragPosition = targetLiftPos;
        activeBlockService?.NotifyDragPositionChanged(this, targetLiftPos);
        OnDragStarted?.Invoke();
        OnBlockLiftRequested?.Invoke(targetLiftPos);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activePointerId) return;
        // 1. Get pointer world position projected onto plane y=0
        Vector3 mouseWorld = GetWorldPositionFromMouse(eventData.position);

        // Update displayed block position (maintaining y=1 and z=z+2 offset from pointer)
        Vector3 dragPos = new Vector3(mouseWorld.x, 1f, mouseWorld.z + 2f);
        OnDragPositionUpdated?.Invoke(dragPos);
        ResolveBlockService()?.NotifyDragPositionChanged(this, dragPos);

        Vector2 center = CenterOffset;
        Vector3 originWorldPos = dragPos - new Vector3(center.x, 0, center.y);
        IGridService activeGridService = ResolveGridService();
        if (activeGridService == null) return;

        Vector2Int originGridPos = activeGridService.GetGridPositionFromWorld(originWorldPos);

        List<CellPlacementData> placementData = GetCellPlacementData(originGridPos, out bool allInBounds);

        // Suppress redundant calls when pointer moves within the same grid coordinate
        if (originGridPos == lastOriginGridPos && allInBounds == wasAllInBounds)
        {
            return;
        }

        lastOriginGridPos = originGridPos;
        wasAllInBounds = allInBounds;

        if (allInBounds)
        {
            activeGridService.RequestPreview(placementData);
        }
        else
        {
            activeGridService.RequestPreview(new List<CellPlacementData>());
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activePointerId) return;

        isDragging = false;
        activePointerId = -1;

        lastOriginGridPos = new Vector2Int(int.MinValue, int.MinValue);
        wasAllInBounds = false;

        IGridService activeGridService = ResolveGridService();
        if (activeGridService == null)
        {
            ResolveBlockService()?.ReleaseDragLock(this);
            OnDragEnded?.Invoke(false);
            OnTrayPositionSet?.Invoke(trayPosition);
            return;
        }

        // Dismiss ghost preview immediately
        activeGridService.RequestPreview(new List<CellPlacementData>());

        // 1. Recalculate pointer position on release to finalize block position
        Vector3 mouseWorld = GetWorldPositionFromMouse(eventData.position);
        Vector3 releasePos = new Vector3(mouseWorld.x, 1f, mouseWorld.z + 2f);
        OnDragPositionUpdated?.Invoke(releasePos);

        Vector2 center = CenterOffset;
        Vector3 originWorldPos = releasePos - new Vector3(center.x, 0, center.y);
        Vector2Int originGridPos = activeGridService.GetGridPositionFromWorld(originWorldPos);

        List<CellPlacementData> placementData = GetCellPlacementData(originGridPos, out bool allInBounds);
        bool isPlaced = false;

        // 2. Evaluate block placement on the grid
        if (allInBounds && activeGridService.CanPlaceBlocks(placementData))
        {
            isPlaced = true;
        }

        if (isPlaced)
        {
            Vector3 snappedOrigin = activeGridService.GetWorldPositionFromGrid(originGridPos);
            Vector3 groundSnapPos = new Vector3(snappedOrigin.x + center.x, -1f, snappedOrigin.z + center.y);

            OnDragEnded?.Invoke(true);

            OnBlockPlaceSlideRequested?.Invoke(groundSnapPos, () =>
            {
                IBlockService activeBlockService = ResolveBlockService();
                activeBlockService?.ReleaseDragLock(this);

                // Placement confirmed on grid!
                IGridService liveGrid = ResolveGridService();
                liveGrid?.PlaceBlocks(placementData);

                // 1. Return block (and its pooled cells) before triggering next batch spawn
                if (activeBlockService != null)
                {
                    activeBlockService.DespawnBlock(slotIndex);
                }
                else
                {
                    PrepareForPoolReturn();
                    IPoolService activePoolService = ResolvePoolService();
                    if (activePoolService != null)
                    {
                        try
                        {
                            activePoolService.ReturnObjectToPool(gameObject);
                        }
                        catch
                        {
                            Destroy(gameObject);
                        }
                    }
                    else
                    {
                        Destroy(gameObject);
                    }
                }

                // 2. Once block is safely returned to pool, notify SpawnService
                if (ServiceLocator.TryGet<ISpawnService>(out var spawnService))
                {
                    spawnService.MarkSlotEmpty(slotIndex);
                }
            });
        }
        else
        {
            ResolveBlockService()?.ReleaseDragLock(this);

            OnDragEnded?.Invoke(false);
            // Failed placement (blocked or dropped out of bounds) -> return to tray
            OnTrayPositionSet?.Invoke(trayPosition);
        }
    }

    private List<CellPlacementData> GetCellPlacementData(Vector2Int originGridPos, out bool allInBounds)
    {
        allInBounds = true;
        var result = new List<CellPlacementData>();

        IGridService activeGridService = ResolveGridService();
        int gridWidth = activeGridService != null ? activeGridService.GridWidth : 8;
        int gridHeight = activeGridService != null ? activeGridService.GridHeight : 8;

        if (model != null && model.ShapeOffsets != null)
        {
            for (int i = 0; i < model.ShapeOffsets.Count; i++)
            {
                var offset = model.ShapeOffsets[i];
                Vector2Int pos = originGridPos + new Vector2Int(offset.x, offset.y);
                if (pos.x < 0 || pos.x >= gridWidth || pos.y < 0 || pos.y >= gridHeight)
                {
                    allInBounds = false;
                }

                int variantId = (model.VariantIds != null && i < model.VariantIds.Length) ? model.VariantIds[i] : 0;
                int rotY = (model.RotationsY != null && i < model.RotationsY.Length) ? model.RotationsY[i] : 0;
                result.Add(new CellPlacementData(pos, model.BlockTypeId, variantId, rotY));
            }
        }

        return result;
    }

    private void EnableInteraction()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        isInteractionEnabled = true;
    }

    // Helper: Raycast from Camera to plane y=0 to find 3D pointer coordinates
    private Vector3 GetWorldPositionFromMouse(Vector2 screenPos)
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return transform.position;
        Plane plane = new Plane(Vector3.up, Vector3.zero);
        Ray ray = mainCamera.ScreenPointToRay(screenPos);


        if (plane.Raycast(ray, out float distance))
        {
            return ray.GetPoint(distance);
        }


        return transform.position;
    }
}
