using System;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;

[DefaultExecutionOrder(10)]
public sealed class ThemeRotationController : MonoBehaviour, IThemeRotationService
{
    [Header("Configuration")]
    [SerializeField] private ThemeRotationProfileSO _profile;

    private readonly ThemeRotationModel _model = new ThemeRotationModel();
    private FeedbackProfilePlayer _feedbackPlayer;
    private IGridService _gridService;
    private IBlockService _blockService;
    private ISpawnService _spawnService;
    private Func<int, int> _randomRange;
    private bool _ownsInteractionLock;
    private bool _isBound;
    private bool _isSlotProcessed;
    private bool _isClearVisualsCompleted;
    private bool _isTrayTransitionCompleted;
    private int _rotationGeneration;

    public bool IsRotationPending => _model.IsRotationPending;
    public int RotationCount => _model.RotationCount;
    public BlockTypeSO CurrentTheme => _model.CurrentTheme;
    public ThemeRotationProfileSO Profile => _profile;

    public event Action<ThemeRotatedEvent> OnThemeRotated;

    private void Awake()
    {
        ServiceLocator.Register<IThemeRotationService>(this);
        _randomRange = max => UnityEngine.Random.Range(0, max);
        _feedbackPlayer = new FeedbackProfilePlayer();

        ServiceLocator.TryGet(out _blockService);
        SelectAndApplyInitialTheme();
    }

    private void Start()
    {
        if (!_isBound)
        {
            ServiceLocator.TryGet(out _gridService);
            ServiceLocator.TryGet(out _blockService);
            ServiceLocator.TryGet(out _spawnService);
            SubscribeEvents();
            _isBound = true;
        }
    }

    private void OnDisable()
    {
        ResetPendingCoordination();
        ReleaseOwnedInteractionLock();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
        ResetPendingCoordination();
        ReleaseOwnedInteractionLock();
        ServiceLocator.Unregister<IThemeRotationService>(this);
    }

    public void InitializeForTest(
        ThemeRotationProfileSO profile,
        IGridService gridService,
        IBlockService blockService,
        ISpawnService spawnService,
        Func<int, int> randomRange = null)
    {
        UnsubscribeEvents();
        ResetPendingCoordination();
        ReleaseOwnedInteractionLock();

        _profile = profile;
        _gridService = gridService;
        _blockService = blockService;
        _spawnService = spawnService;
        _randomRange = randomRange ?? (max => UnityEngine.Random.Range(0, max));
        _feedbackPlayer ??= new FeedbackProfilePlayer();

        SelectAndApplyInitialTheme();
        SubscribeEvents();
        _isBound = true;
    }

    private void SelectAndApplyInitialTheme()
    {
        if (_profile == null || !_profile.enabled || _profile.entries == null || _profile.entries.Length == 0)
        {
            if (_blockService != null && _blockService.CurrentBlockType != null)
            {
                _model.SetInitialTheme(_blockService.CurrentBlockType);
            }
            return;
        }

        BlockTypeSO initial = _model.SelectInitialTheme(_profile.entries, _randomRange);
        if (initial != null && _blockService != null)
        {
            _blockService.SetBlockType(initial);
        }
    }

    private void SubscribeEvents()
    {
        if (_gridService != null)
        {
            _gridService.OnPlacementResolved -= HandlePlacementResolved;
            _gridService.OnPlacementResolved += HandlePlacementResolved;
            _gridService.OnClearVisualsCompleted -= HandleClearVisualsCompleted;
            _gridService.OnClearVisualsCompleted += HandleClearVisualsCompleted;
        }
    }

    private void UnsubscribeEvents()
    {
        if (_gridService != null)
        {
            _gridService.OnPlacementResolved -= HandlePlacementResolved;
            _gridService.OnClearVisualsCompleted -= HandleClearVisualsCompleted;
        }
    }

    private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
    {
        if (_profile == null || !_profile.enabled) return;
        if (!isAllClear || totalLinesCleared <= 0) return;

        if (!_model.IsRotationPending)
        {
            _model.MarkPending();
            _rotationGeneration++;
            _isSlotProcessed = false;
            _isTrayTransitionCompleted = false;
            AcquireInteractionLockOnce();
        }

        _isClearVisualsCompleted = (_gridService == null || !_gridService.HasActiveClearVisuals);

        if (_profile.startTiming == ThemeRotationStartTiming.AfterClearVisuals && _isClearVisualsCompleted)
        {
            CommitPendingThemeRotation(_rotationGeneration);
        }
    }

    /// <summary>
    /// Triggered by SpawnController right after MarkSlotEmpty processes the placed tray slot,
    /// allowing tray transition to start in parallel with board clear visuals when configured.
    /// </summary>
    public void CommitPendingAfterPlacement()
    {
        if (!_model.IsRotationPending) return;

        _isSlotProcessed = true;
        if (_profile == null ||
            _profile.startTiming == ThemeRotationStartTiming.AfterPlacement ||
            _isClearVisualsCompleted)
        {
            CommitPendingThemeRotation(_rotationGeneration);
        }
    }

    private void HandleClearVisualsCompleted()
    {
        _isClearVisualsCompleted = true;

        if (_model.IsRotationPending &&
            (_profile == null ||
             _profile.startTiming == ThemeRotationStartTiming.AfterClearVisuals ||
             _isSlotProcessed))
        {
            CommitPendingThemeRotation(_rotationGeneration);
        }
        else
        {
            TryReleaseLockWhenAllDone();
        }
    }

    private void CommitPendingThemeRotation(int generation)
    {
        if (!_model.IsRotationPending || generation != _rotationGeneration) return;

        if (_profile == null || !_profile.enabled)
        {
            _model.ClearPending();
            OnTrayTransitionFinished(generation);
            return;
        }

        string prevId = _model.CurrentTheme != null ? _model.CurrentTheme.typeId : string.Empty;
        BlockTypeSO nextTheme = _model.SelectNextTheme(
            _profile.entries,
            _profile.avoidImmediateRepeat,
            _randomRange);

        if (nextTheme == null)
        {
            OnTrayTransitionFinished(generation);
            return;
        }

        _blockService?.SetBlockType(nextTheme);

        ThemeTransitionSO transition = _profile.transition;
        if (transition != null && transition.feedbackProfile != null && _feedbackPlayer != null)
        {
            _feedbackPlayer.TryPlay(transition.feedbackProfile, Vector3.zero);
        }

        float transitionDuration = transition != null ? transition.GetTotalDuration(3) : 0f;
        OnThemeRotated?.Invoke(new ThemeRotatedEvent(prevId, nextTheme.typeId, _model.RotationCount, transitionDuration));

        if (_spawnService != null)
        {
            _spawnService.ApplyNewThemeToTray(nextTheme, transition, () => OnTrayTransitionFinished(generation));
        }
        else
        {
            OnTrayTransitionFinished(generation);
        }
    }

    private void OnTrayTransitionFinished(int generation)
    {
        if (generation != _rotationGeneration) return;
        _isTrayTransitionCompleted = true;
        TryReleaseLockWhenAllDone();
    }

    private bool RequiresClearVisualsBeforeUnlock =>
        _profile != null && _profile.startTiming == ThemeRotationStartTiming.AfterClearVisuals;

    private void TryReleaseLockWhenAllDone()
    {
        bool clearSatisfied = !RequiresClearVisualsBeforeUnlock || _isClearVisualsCompleted;
        if (clearSatisfied && _isTrayTransitionCompleted && !_model.IsRotationPending)
        {
            ReleaseOwnedInteractionLock();
        }
    }

    private void ResetPendingCoordination()
    {
        _model.ClearPending();
        _isSlotProcessed = false;
        _isClearVisualsCompleted = false;
        _isTrayTransitionCompleted = false;
        _rotationGeneration++;
    }

    private void AcquireInteractionLockOnce()
    {
        if (_ownsInteractionLock || _blockService == null) return;
        _ownsInteractionLock = true;
        _blockService.AcquireInteractionLock();
    }

    private void ReleaseOwnedInteractionLock()
    {
        if (!_ownsInteractionLock) return;
        _ownsInteractionLock = false;
        _blockService?.ReleaseInteractionLock();
    }

#if UNITY_EDITOR
    public bool EditorTriggerThemeRotation(
        TrayThemeTransitionAnimationSO animationOverride,
        ThemeTransitionSO transitionOverride,
        out string statusMessage)
    {
        if (_ownsInteractionLock || _model.IsRotationPending)
        {
            statusMessage = "Theme transition is already in progress.";
            return false;
        }

        if (_blockService == null || _spawnService == null)
        {
            statusMessage = "PlayScene block/spawn services are not ready.";
            return false;
        }

        if (!_blockService.HasActiveBlocks)
        {
            statusMessage = "Tray has no active blocks to animate.";
            return false;
        }

        string prevId = _model.CurrentTheme != null
            ? _model.CurrentTheme.typeId
            : (_blockService.CurrentBlockType != null ? _blockService.CurrentBlockType.typeId : string.Empty);

        BlockTypeSO nextTheme = ResolveNextEditorTestTheme();
        if (nextTheme == null)
        {
            statusMessage = "No candidate block theme found in profile or database.";
            return false;
        }

        _rotationGeneration++;
        int generation = _rotationGeneration;
        _isClearVisualsCompleted = true;
        _isTrayTransitionCompleted = false;
        AcquireInteractionLockOnce();

        _blockService.SetBlockType(nextTheme);
        ThemeTransitionSO activeTransition = transitionOverride != null
            ? transitionOverride
            : (_profile != null ? _profile.transition : null);

        if (activeTransition != null && activeTransition.feedbackProfile != null && _feedbackPlayer != null)
        {
            _feedbackPlayer.TryPlay(activeTransition.feedbackProfile, Vector3.zero);
        }

        float transitionDuration = activeTransition != null ? activeTransition.GetTotalDuration(3) : 0f;
        OnThemeRotated?.Invoke(new ThemeRotatedEvent(prevId, nextTheme.typeId, _model.RotationCount, transitionDuration));

        if (_spawnService is SpawnController spawnController)
        {
            spawnController.EditorApplyNewThemeToTray(
                nextTheme,
                activeTransition,
                animationOverride,
                () => OnTrayTransitionFinished(generation));
        }
        else
        {
            _spawnService.ApplyNewThemeToTray(
                nextTheme,
                activeTransition,
                () => OnTrayTransitionFinished(generation));
        }

        string animName = animationOverride != null ? animationOverride.name : "Configured Transition";
        statusMessage = $"Switched '{prevId}' -> '{nextTheme.typeId}' ({animName}).";
        return true;
    }

    private BlockTypeSO ResolveNextEditorTestTheme()
    {
        if (_profile != null && _profile.entries != null && _profile.entries.Length > 0)
        {
            BlockTypeSO selected = _model.SelectNextTheme(_profile.entries, avoidImmediateRepeat: true, _randomRange);
            if (selected != null) return selected;
        }

        BlockTypeDatabaseSO database = _blockService != null ? _blockService.Database : null;
        if (database != null && database.blockTypes != null && database.blockTypes.Length > 0)
        {
            BlockTypeSO current = _blockService.CurrentBlockType;
            for (int i = 0; i < database.blockTypes.Length; i++)
            {
                BlockTypeSO candidate = database.blockTypes[i];
                if (candidate != null && candidate != current)
                {
                    _model.SetInitialTheme(candidate);
                    return candidate;
                }
            }

            if (database.blockTypes[0] != null)
            {
                _model.SetInitialTheme(database.blockTypes[0]);
                return database.blockTypes[0];
            }
        }

        return _blockService != null ? _blockService.CurrentBlockType : null;
    }
#endif
}
