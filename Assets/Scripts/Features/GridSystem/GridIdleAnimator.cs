using UnityEngine;

/// <summary>
/// Passive View satellite MonoBehaviour attached to GridView to coordinate ambient Board Idle animations
/// (micro-fidgets, sleepy nods, neighbor twin glances, diagonal waves, and follow-drag tilt).
/// Strictly follows MVC (queries IGridService/IBlockService, zero GridModel matrix searches, zero Update GC allocations)
/// and dotween.md (tracks cell precedence and restores canonical rest poses before PreClear/Clear/Pooling).
/// </summary>
[DisallowMultipleComponent]
public class GridIdleAnimator : MonoBehaviour
{
    private const int BoardSize = 8;
    private const int MaxCells = BoardSize * BoardSize;
    private const int MaxAdjacentPairs = 112;

    private struct IdleCellSlot
    {
        public bool isRegistered;
        public bool isPreClearLocked;
        public bool isFollowTilted;
        public bool hasOneShotActive;
        public bool oneShotUsesPivot;
        public GameObject blockObject;
        public BoardIdleCellRig pivotRig;
        public BoardIdleCellRig rootRig;
        public float placementLockUntil;
        public float animEndsAt;
        public float cooldownUntil;
    }

    private readonly IdleCellSlot[,] _slots = new IdleCellSlot[BoardSize, BoardSize];
    private readonly Vector2Int[] _cellBuffer = new Vector2Int[MaxCells];
    private readonly BoardAdjacentWorldPair[] _pairBuffer = new BoardAdjacentWorldPair[MaxAdjacentPairs];
    private readonly int[] _eligibleIndices = new int[MaxCells];

    private IGridService _gridService;
    private IBlockService _blockService;
    private BlockTypeSO _cachedBlockType;
    private BoardIdleProfileSO _profile;

    private float _lastPlayerActivityTime;
    private float _nextMicroFidgetTime;
    private float _nextTwinGlanceTime;
    private float _nextWaveAllowedTime;
    private bool _wasDragging;
    private float _testTimeOverride = -1f;

    private float CurrentTime => _testTimeOverride >= 0f ? _testTimeOverride : Time.time;

    public void Initialize(IGridService gridService, IBlockService blockService)
    {
        _gridService = gridService;
        _blockService = blockService;
        float now = CurrentTime;
        _lastPlayerActivityTime = now;
        ScheduleInitialTimers(now);
        SyncProfileFromBlockService();
    }

    public void SetProfile(BoardIdleProfileSO profile)
    {
        if (_profile == profile) return;
        CancelAllActiveAnimations();
        _profile = profile;
        ScheduleInitialTimers(CurrentTime);
    }

    public void NotifyPlayerActivity()
    {
        _lastPlayerActivityTime = CurrentTime;
    }

    public void SetTestTime(float timeSeconds)
    {
        _testTimeOverride = Mathf.Max(0f, timeSeconds);
    }

    public void ClearTestTime()
    {
        _testTimeOverride = -1f;
    }

    public void RegisterCell(Vector2Int gridPos, GameObject blockObj, bool isInitialBoard)
    {
        if (!IsWithinBounds(gridPos) || blockObj == null) return;

        ref IdleCellSlot slot = ref _slots[gridPos.x, gridPos.y];
        if (slot.isRegistered)
        {
            RestoreSlotRigs(ref slot);
        }

        Transform blockTransform = blockObj.transform;
        slot.isRegistered = true;
        slot.isPreClearLocked = false;
        slot.isFollowTilted = false;
        slot.hasOneShotActive = false;
        slot.oneShotUsesPivot = true;
        slot.blockObject = blockObj;
        slot.pivotRig = BoardIdleAnimationSO.ResolveRig(gridPos, blockTransform, preferPivot: true);
        slot.rootRig = BoardIdleAnimationSO.ResolveRig(gridPos, blockTransform, preferPivot: false);

        float now = CurrentTime;
        float lockDuration = _profile != null ? _profile.postPlacementLockDuration : 0.35f;
        float delay = isInitialBoard ? Random.Range(0.2f, 0.7f) : lockDuration;
        slot.placementLockUntil = now + Mathf.Max(0f, delay);
        slot.animEndsAt = slot.placementLockUntil;
        slot.cooldownUntil = slot.placementLockUntil;
    }

    public void UnregisterCell(Vector2Int gridPos)
    {
        if (!IsWithinBounds(gridPos)) return;
        ref IdleCellSlot slot = ref _slots[gridPos.x, gridPos.y];
        if (!slot.isRegistered) return;

        RestoreSlotRigs(ref slot);
        slot = default;
    }

    public void SetPreClearLocked(Vector2Int gridPos, bool locked)
    {
        if (!IsWithinBounds(gridPos)) return;
        ref IdleCellSlot slot = ref _slots[gridPos.x, gridPos.y];
        if (!slot.isRegistered) return;

        if (locked)
        {
            if (slot.hasOneShotActive || slot.isFollowTilted)
            {
                RestoreSlotRigs(ref slot);
            }
            slot.hasOneShotActive = false;
            slot.isFollowTilted = false;
            slot.isPreClearLocked = true;
            slot.animEndsAt = CurrentTime;
        }
        else if (slot.isPreClearLocked)
        {
            slot.isPreClearLocked = false;
            float cooldown = _profile != null ? _profile.postPreClearCooldown : 0.15f;
            float resumeTime = CurrentTime + Mathf.Max(0f, cooldown);
            if (slot.cooldownUntil < resumeTime) slot.cooldownUntil = resumeTime;
        }
    }

    public void ResetAll()
    {
        for (int col = 0; col < BoardSize; col++)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                if (_slots[col, row].isRegistered)
                {
                    RestoreSlotRigs(ref _slots[col, row]);
                }
                _slots[col, row] = default;
            }
        }
        _wasDragging = false;
    }

    private void Update()
    {
        SyncProfileFromBlockService();
        if (_profile == null || _gridService == null) return;

        float now = CurrentTime;
        bool isDragging = _blockService != null && _blockService.IsAnyBlockDragging;
        bool isStressed = _gridService.IsInStress;

        if (isDragging)
        {
            _lastPlayerActivityTime = now;
            _wasDragging = true;
            UpdateFollowDrag(Time.deltaTime, dragActive: true);
            return;
        }

        if (_wasDragging)
        {
            _lastPlayerActivityTime = now;
            _wasDragging = false;
        }

        UpdateFollowDrag(Time.deltaTime, dragActive: false);

        float inactiveDuration = now - _lastPlayerActivityTime;
        bool allowSleepAndWave = !(isStressed && _profile.suppressSleepAndWaveDuringStress);

        if (allowSleepAndWave && _profile.lazyWaveAnimation != null
            && inactiveDuration >= _profile.waveInactivityThreshold && now >= _nextWaveAllowedTime)
        {
            if (ExecuteLazyWave(now) > 0)
            {
                _nextWaveAllowedTime = now + Mathf.Max(1f, _profile.waveRepeatInterval);
            }
        }

        if (_profile.twinGlanceAnimation != null && now >= _nextTwinGlanceTime)
        {
            ExecuteTwinGlance(now);
            _nextTwinGlanceTime = now + SampleRange(_profile.twinGlanceIntervalRange, 4.2f, 6.8f);
        }

        if (now >= _nextMicroFidgetTime)
        {
            ExecuteMicroFidget(now, inactiveDuration, allowSleepAndWave);
            _nextMicroFidgetTime = now + SampleRange(_profile.microFidgetIntervalRange, 1.6f, 2.8f);
        }
    }

    public bool TriggerMicroFidgetStepForTest()
    {
        if (_profile == null || _gridService == null) return false;
        float now = CurrentTime;
        bool allowSleep = !(_gridService.IsInStress && _profile.suppressSleepAndWaveDuringStress);
        return ExecuteMicroFidget(now, now - _lastPlayerActivityTime, allowSleep) > 0;
    }

    public bool TriggerTwinGlanceStepForTest()
    {
        if (_profile == null || _gridService == null) return false;
        return ExecuteTwinGlance(CurrentTime);
    }

    public int TriggerLazyWaveForTest()
    {
        if (_profile == null || _gridService == null) return 0;
        return ExecuteLazyWave(CurrentTime);
    }

    public void StepFollowDragForTest(float dt)
    {
        if (_profile == null || _gridService == null) return;
        bool isDragging = _blockService != null && _blockService.IsAnyBlockDragging;
        UpdateFollowDrag(dt, isDragging);
    }

    private int ExecuteMicroFidget(float now, float inactiveDuration, bool allowSleep)
    {
        int totalCandidates = _gridService.GetIdleCandidateCells(_cellBuffer);
        int eligibleCount = CollectEligibleCellIndices(totalCandidates, now, respectPerCellCooldown: true);
        if (eligibleCount == 0) return 0;

        bool canUseSleepy = allowSleep
            && inactiveDuration >= _profile.sleepInactivityThreshold
            && _profile.sleepyIdlePool != null
            && _profile.sleepyIdlePool.Length > 0;

        int minPick = Mathf.Clamp(_profile.cellsPerMicroFidgetRange.x, 1, eligibleCount);
        int maxPick = Mathf.Clamp(_profile.cellsPerMicroFidgetRange.y, minPick, eligibleCount);
        int pickCount = Random.Range(minPick, maxPick + 1);
        int started = 0;

        for (int i = 0; i < pickCount; i++)
        {
            int pickSlotIdx = Random.Range(0, eligibleCount);
            int cellBufferIdx = _eligibleIndices[pickSlotIdx];
            _eligibleIndices[pickSlotIdx] = _eligibleIndices[eligibleCount - 1];
            eligibleCount--;

            BoardIdleAnimationSO chosen = null;
            if (canUseSleepy && Random.value < _profile.sleepReplaceMicroChance)
            {
                chosen = BoardIdleProfileSO.PickWeighted(_profile.sleepyIdlePool);
            }
            if (chosen == null)
            {
                chosen = BoardIdleProfileSO.PickWeighted(_profile.microFidgetPool);
            }

            if (chosen != null && StartOneShotOnCell(_cellBuffer[cellBufferIdx], chosen, BoardIdleContext.Default, now))
            {
                started++;
            }
        }

        return started;
    }

    private bool ExecuteTwinGlance(float now)
    {
        if (_profile.twinGlanceAnimation == null) return false;
        int pairCount = _gridService.GetIdleAdjacentPairs(_pairBuffer);
        int eligiblePairCount = 0;

        for (int i = 0; i < pairCount && eligiblePairCount < _eligibleIndices.Length; i++)
        {
            BoardAdjacentWorldPair pair = _pairBuffer[i];
            if (IsCellEligibleForOneShot(pair.CellA, now, respectCooldown: true)
                && IsCellEligibleForOneShot(pair.CellB, now, respectCooldown: true))
            {
                _eligibleIndices[eligiblePairCount++] = i;
            }
        }

        if (eligiblePairCount == 0) return false;

        BoardAdjacentWorldPair chosenPair = _pairBuffer[_eligibleIndices[Random.Range(0, eligiblePairCount)]];
        TwinGlanceBoardIdleSO twinAnim = _profile.twinGlanceAnimation;
        var ctxA = new BoardIdleContext(chosenPair.WorldDirAToB, 0f, 1f);
        var ctxB = new BoardIdleContext(-chosenPair.WorldDirAToB, twinAnim.partnerResponseDelay, 1f);

        bool startedA = StartOneShotOnCell(chosenPair.CellA, twinAnim, ctxA, now);
        bool startedB = StartOneShotOnCell(chosenPair.CellB, twinAnim, ctxB, now);
        return startedA || startedB;
    }

    private int ExecuteLazyWave(float now)
    {
        if (_profile.lazyWaveAnimation == null) return 0;
        int count = _gridService.GetIdleCandidateCells(_cellBuffer);
        int started = 0;

        for (int i = 0; i < count; i++)
        {
            Vector2Int pos = _cellBuffer[i];
            if (!IsCellEligibleForOneShot(pos, now, respectCooldown: false)) continue;
            if (StartOneShotOnCell(pos, _profile.lazyWaveAnimation, BoardIdleContext.Default, now))
            {
                started++;
            }
        }

        return started;
    }

    private void UpdateFollowDrag(float dt, bool dragActive)
    {
        FollowDragIdleSettings settings = _profile.followDrag;
        Vector3 dragWorldPos = Vector3.zero;
        bool hasDragPos = dragActive && settings != null && settings.enabled
            && _blockService != null && _blockService.TryGetCurrentDragWorldPosition(out dragWorldPos);

        float safeDt = Mathf.Max(0f, dt);
        float now = CurrentTime;
        float radiusSq = settings != null ? settings.radius * settings.radius : 0f;
        float followT = settings != null ? 1f - Mathf.Exp(-settings.followSharpness * safeDt) : 1f;
        float returnT = settings != null ? 1f - Mathf.Exp(-settings.returnSharpness * safeDt) : 1f;

        for (int col = 0; col < BoardSize; col++)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                ref IdleCellSlot slot = ref _slots[col, row];
                if (!slot.isRegistered || slot.isPreClearLocked || slot.blockObject == null) continue;

                if (slot.hasOneShotActive)
                {
                    if (now < slot.animEndsAt) continue;
                    slot.hasOneShotActive = false;
                }

                if (now < slot.placementLockUntil) continue;

                ref readonly BoardIdleCellRig rig = ref (settings != null && settings.requireSeparatePivot
                    ? ref slot.pivotRig
                    : ref (slot.pivotRig.hasSeparatePivot ? ref slot.pivotRig : ref slot.rootRig));

                if (!rig.IsValid || (settings != null && settings.requireSeparatePivot && !rig.hasSeparatePivot)) continue;

                bool shouldTilt = false;
                Quaternion desiredRot = rig.restLocalRotation;

                if (hasDragPos)
                {
                    Vector3 cellWorldPos = rig.root.position;
                    Vector3 toDrag = dragWorldPos - cellWorldPos;
                    toDrag.y = 0f;
                    float distSq = toDrag.sqrMagnitude;
                    if (distSq <= radiusSq && distSq > 0.0001f)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        float falloff = 1f - Mathf.Clamp01(dist / Mathf.Max(0.01f, settings.radius));
                        float angle = settings.maxTiltAngle * Mathf.Lerp(0.35f, 1f, falloff);
                        desiredRot = BoardIdleAnimationSO.ComputeSurfaceTiltRotation(rig, toDrag, angle);
                        shouldTilt = true;
                    }
                }

                if (shouldTilt)
                {
                    rig.target.localRotation = Quaternion.Slerp(rig.target.localRotation, desiredRot, followT);
                    slot.isFollowTilted = true;
                }
                else if (slot.isFollowTilted)
                {
                    rig.target.localRotation = Quaternion.Slerp(rig.target.localRotation, rig.restLocalRotation, returnT);
                    if (Quaternion.Angle(rig.target.localRotation, rig.restLocalRotation) <= 0.15f)
                    {
                        rig.target.localRotation = rig.restLocalRotation;
                        slot.isFollowTilted = false;
                    }
                }
            }
        }
    }

    private int CollectEligibleCellIndices(int candidateCount, float now, bool respectPerCellCooldown)
    {
        int eligibleCount = 0;
        for (int i = 0; i < candidateCount && eligibleCount < _eligibleIndices.Length; i++)
        {
            if (IsCellEligibleForOneShot(_cellBuffer[i], now, respectPerCellCooldown))
            {
                _eligibleIndices[eligibleCount++] = i;
            }
        }
        return eligibleCount;
    }

    private bool IsCellEligibleForOneShot(Vector2Int gridPos, float now, bool respectCooldown)
    {
        if (!IsWithinBounds(gridPos)) return false;
        ref IdleCellSlot slot = ref _slots[gridPos.x, gridPos.y];
        if (!slot.isRegistered || slot.isPreClearLocked || slot.blockObject == null || !slot.blockObject.activeInHierarchy)
        {
            return false;
        }

        if (slot.hasOneShotActive)
        {
            if (now < slot.animEndsAt) return false;
            slot.hasOneShotActive = false;
        }

        if (now < slot.placementLockUntil) return false;
        if (respectCooldown && now < slot.cooldownUntil) return false;
        return true;
    }

    private bool StartOneShotOnCell(
        Vector2Int gridPos,
        BoardIdleAnimationSO animation,
        in BoardIdleContext context,
        float now)
    {
        if (animation == null || !IsWithinBounds(gridPos)) return false;
        ref IdleCellSlot slot = ref _slots[gridPos.x, gridPos.y];
        if (!slot.isRegistered || slot.blockObject == null) return false;

        if (slot.isFollowTilted)
        {
            BoardIdleAnimationSO.RestoreTransform(slot.pivotRig);
            BoardIdleAnimationSO.RestoreTransform(slot.rootRig);
            slot.isFollowTilted = false;
        }

        bool usePivot = animation.preferAnimationPivot && slot.pivotRig.hasSeparatePivot;
        ref readonly BoardIdleCellRig rig = ref (usePivot ? ref slot.pivotRig : ref slot.rootRig);
        if (!rig.IsValid) return false;

        float duration = animation.Play(rig, context);
        if (duration <= 0f) return false;

        float perCellCd = _profile != null ? _profile.perCellCooldown : 2.0f;
        slot.hasOneShotActive = true;
        slot.oneShotUsesPivot = usePivot;
        slot.animEndsAt = now + duration;
        slot.cooldownUntil = slot.animEndsAt + Mathf.Max(0f, perCellCd);
        return true;
    }

    private void SyncProfileFromBlockService()
    {
        if (_blockService == null) return;
        BlockTypeSO current = _blockService.CurrentBlockType;
        if (current != _cachedBlockType)
        {
            _cachedBlockType = current;
            SetProfile(current != null ? current.boardIdleProfile : null);
        }
    }

    private void CancelAllActiveAnimations()
    {
        for (int col = 0; col < BoardSize; col++)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                ref IdleCellSlot slot = ref _slots[col, row];
                if (!slot.isRegistered) continue;
                RestoreSlotRigs(ref slot);
                slot.hasOneShotActive = false;
                slot.isFollowTilted = false;
                slot.animEndsAt = CurrentTime;
            }
        }
    }

    private void ScheduleInitialTimers(float now)
    {
        _nextMicroFidgetTime = now + (_profile != null
            ? SampleRange(_profile.microFidgetIntervalRange, 1.6f, 2.8f)
            : 2.0f);
        _nextTwinGlanceTime = now + (_profile != null
            ? SampleRange(_profile.twinGlanceIntervalRange, 4.2f, 6.8f)
            : 5.0f);
        _nextWaveAllowedTime = now;
    }

    private static void RestoreSlotRigs(ref IdleCellSlot slot)
    {
        BoardIdleAnimationSO.KillAndRestore(slot.pivotRig);
        if (slot.rootRig.target != slot.pivotRig.target)
        {
            BoardIdleAnimationSO.KillAndRestore(slot.rootRig);
        }
    }

    private static float SampleRange(Vector2 range, float defaultMin, float defaultMax)
    {
        float min = range.x > 0.05f ? range.x : defaultMin;
        float max = Mathf.Max(min, range.y > 0.05f ? range.y : defaultMax);
        return Random.Range(min, max);
    }

    private static bool IsWithinBounds(Vector2Int pos)
    {
        return (uint)pos.x < BoardSize && (uint)pos.y < BoardSize;
    }
}
