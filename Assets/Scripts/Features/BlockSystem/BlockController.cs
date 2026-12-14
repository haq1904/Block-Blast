using System;
using System.Collections.Generic;
using BlockBlast.Features.BlockSystem;
using UnityEngine;
using UnityEngine.EventSystems;

public class BlockController : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public const float DragHeightY = 1f;
    public const float DragLiftOffsetZ = 2f;
    public const float InstantFollowSensitivityThreshold = 1.74f;
    private const float MinFollowRate = 14f;
    private const float FollowRateSpreadRatio = 8f;
    private const float SmoothFollowMaxSensitivity = 1.70f;
    private const float FollowSnapSqrThreshold = 0.000025f;

    [Header("Drag Offset")]
    [Tooltip("World-space Z offset placing the dragged shape above the touch point.")]
    [SerializeField] private float dragLiftOffsetZ = DragLiftOffsetZ;
    [Tooltip("World-space Y height while lifting and dragging the shape.")]
    [SerializeField] private float dragHeightY = DragHeightY;

    private BlockModel model;
    private IGridService gridService;
    private IBlockService blockService;
    private IDragSettingsService dragSettingsService;
    private Camera mainCamera;

    // Original tray position to return to if drop fails
    private Vector3 trayPosition;
    private int slotIndex;
    private Vector3 targetDragPosition;
    private Vector3 currentDragPosition;
    private bool hasDragPointerTarget;

    private IPoolService poolService;
    private Vector2Int lastOriginGridPos = new Vector2Int(int.MinValue, int.MinValue);
    private bool wasAllInBounds = false;

    // Pure C# events for View communication (Tier 1 Event standard)
    public event Action<List<(int x, int y)>, Vector2, int[], int[]> OnShapeAssigned;
    public event Action<Vector3> OnTrayPositionSet;
    public event Action<Vector3> OnDragPositionUpdated;
    public event Action<Vector3> OnDragVelocityUpdated;
    public event Action OnDragStarted;
    public event Action<Vector3, float> OnBlockLiftRequested;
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
        ResolveDragSettingsService();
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

    private IDragSettingsService ResolveDragSettingsService()
    {
        if (!IsLiveService(dragSettingsService))
        {
            dragSettingsService = null;
            ServiceLocator.TryGet<IDragSettingsService>(out dragSettingsService);
        }

        return IsLiveService(dragSettingsService) ? dragSettingsService : null;
    }

    public float ResolveDragSensitivity()
    {
        IDragSettingsService activeSettings = ResolveDragSettingsService();
        return activeSettings != null
            ? activeSettings.DragSensitivity
            : DragSettingsService.DefaultSensitivityValue;
    }

    public static Vector3 ComputePointerDragTargetPosition(
        Vector3 pointerWorld,
        float heightY = DragHeightY,
        float liftOffsetZ = DragLiftOffsetZ)
    {
        return new Vector3(pointerWorld.x, heightY, pointerWorld.z + liftOffsetZ);
    }

    public static float ComputeDragFollowRate(float sensitivity)
    {
        float safeSensitivity = float.IsNaN(sensitivity) || float.IsInfinity(sensitivity)
            ? DragSettingsService.DefaultSensitivityValue
            : Mathf.Clamp(sensitivity, DragSettingsService.DefaultMinSensitivity, DragSettingsService.DefaultMaxSensitivity);

        if (safeSensitivity >= InstantFollowSensitivityThreshold)
        {
            return float.PositiveInfinity;
        }

        float t = Mathf.InverseLerp(DragSettingsService.DefaultMinSensitivity, SmoothFollowMaxSensitivity, safeSensitivity);
        return MinFollowRate * Mathf.Pow(FollowRateSpreadRatio, t);
    }

    public static Vector3 StepDragFollowPosition(
        Vector3 currentPosition,
        Vector3 targetPosition,
        float sensitivity,
        float deltaTime)
    {
        float followRate = ComputeDragFollowRate(sensitivity);
        if (float.IsPositiveInfinity(followRate))
        {
            return targetPosition;
        }

        if (deltaTime <= 0f)
        {
            return new Vector3(currentPosition.x, targetPosition.y, currentPosition.z);
        }

        float alpha = 1f - Mathf.Exp(-followRate * deltaTime);
        float nextX = Mathf.LerpUnclamped(currentPosition.x, targetPosition.x, alpha);
        float nextZ = Mathf.LerpUnclamped(currentPosition.z, targetPosition.z, alpha);

        float dx = targetPosition.x - nextX;
        float dz = targetPosition.z - nextZ;
        if (dx * dx + dz * dz <= FollowSnapSqrThreshold)
        {
            return targetPosition;
        }

        return new Vector3(nextX, targetPosition.y, nextZ);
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
        ResolveDragSettingsService();
    }

    private void Update()
    {
        if (isDragging)
        {
            if (hasDragPointerTarget)
            {
                Vector3 nextPos = StepDragFollowPosition(
                    currentDragPosition,
                    targetDragPosition,
                    ResolveDragSensitivity(),
                    Time.deltaTime);

                if ((nextPos - currentDragPosition).sqrMagnitude > 0f)
                {
                    currentDragPosition = nextPos;
                    ApplyDragPositionAndPreview(currentDragPosition);
                }
            }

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
        hasDragPointerTarget = false;
        gridService = null;
        blockService = null;
        dragSettingsService = null;
        mainCamera = null;
    }

    public void PrepareForPoolReturn()
    {
        isInteractionEnabled = false;
        isDragging = false;
        activePointerId = -1;
        hasDragPointerTarget = false;
        targetDragPosition = Vector3.zero;
        currentDragPosition = Vector3.zero;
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
        ResolveDragSettingsService();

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

        // On initial touch: lift using configured Y/Z offsets (lift duration scales with drag sensitivity)
        Vector3 targetLiftPos = new Vector3(trayPosition.x, dragHeightY, trayPosition.z + dragLiftOffsetZ);
        targetDragPosition = targetLiftPos;
        currentDragPosition = targetLiftPos;
        hasDragPointerTarget = false;
        isDragging = true;
        lastDragPosition = targetLiftPos;
        activeBlockService?.NotifyDragPositionChanged(this, targetLiftPos);
        OnDragStarted?.Invoke();
        OnBlockLiftRequested?.Invoke(targetLiftPos, ResolveDragSensitivity());
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activePointerId) return;

        // Keep configured touch offset (mouseWorld.x, dragHeightY, mouseWorld.z + dragLiftOffsetZ); sensitivity controls follow speed
        Vector3 mouseWorld = GetWorldPositionFromMouse(eventData.position);
        targetDragPosition = ComputePointerDragTargetPosition(mouseWorld, dragHeightY, dragLiftOffsetZ);
        hasDragPointerTarget = true;

        if (float.IsPositiveInfinity(ComputeDragFollowRate(ResolveDragSensitivity())))
        {
            currentDragPosition = targetDragPosition;
            ApplyDragPositionAndPreview(currentDragPosition);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activePointerId) return;

        isDragging = false;
        activePointerId = -1;

        bool hadPointerTarget = hasDragPointerTarget;
        hasDragPointerTarget = false;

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

        // Match displayed block and ghost preview position on release
        if (hadPointerTarget && float.IsPositiveInfinity(ComputeDragFollowRate(ResolveDragSensitivity())))
        {
            currentDragPosition = ComputePointerDragTargetPosition(GetWorldPositionFromMouse(eventData.position), dragHeightY, dragLiftOffsetZ);
        }

        Vector3 releasePos = currentDragPosition;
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

    private void ApplyDragPositionAndPreview(Vector3 dragPos)
    {
        OnDragPositionUpdated?.Invoke(dragPos);
        ResolveBlockService()?.NotifyDragPositionChanged(this, dragPos);

        Vector2 center = CenterOffset;
        Vector3 originWorldPos = dragPos - new Vector3(center.x, 0, center.y);
        IGridService activeGridService = ResolveGridService();
        if (activeGridService == null) return;

        Vector2Int originGridPos = activeGridService.GetGridPositionFromWorld(originWorldPos);
        List<CellPlacementData> placementData = GetCellPlacementData(originGridPos, out bool allInBounds);

        // Suppress redundant calls when block moves within the same grid coordinate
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
