using UnityEngine;
using UnityEngine.Serialization;

public enum PreClearSelectionMode
{
    Single,         // Uses single preClearAnimation
    RandomFromList  // Randomly picks from preClearAnimationPool
}

public enum PlacementAnimationSelectionMode
{
    Single,
    RandomFromList
}

/// <summary>
/// Snapshot of resolved clear presentation assets for a single line axis.
/// </summary>
public readonly struct ResolvedClearFeedback
{
    public readonly ClearAnimationSO Animation;
    public readonly ClearStaggerSO Stagger;
    public readonly ClearSweeperBase Sweeper;
    public readonly GameObject PropPrefab;

    public ResolvedClearFeedback(
        ClearAnimationSO animation,
        ClearStaggerSO stagger,
        ClearSweeperBase sweeper,
        GameObject propPrefab)
    {
        Animation = animation;
        Stagger = stagger;
        Sweeper = sweeper;
        PropPrefab = propPrefab;
    }
}

[CreateAssetMenu(fileName = "NewBlockType", menuName = "Block Blast/Block Type")]
public class BlockTypeSO : ScriptableObject
{
    [Header("Identity")]
    public string typeId = "wood_crate";
    public string displayName = "Wood Crate";

    [Header("3D Variants by Integer ID")]
    [Tooltip("List of 3D cell variants, each mapped to a unique integer variantId.")]
    public BlockVariantData[] variants;

    [Tooltip("Semi-transparent material applied at runtime to cell prefabs to generate shadow blocks.")]
    public Material shadowMaterial;

    [Header("Color Palette Rules")]
    [Range(0f, 1f)]
    [Tooltip("Probability (0.0 to 1.0) of mixing multiple variants within a single shape. 0 = 100% monochrome, 1 = 100% mixed variants, 0.5 = 50/50 balance.")]
    public float mixedVariantChance = 0f;

    [Tooltip("If true, each individual cell in a spawned shape is randomly rotated by 0, 90, 180, or 270 degrees around the Y axis.")]
    public bool randomCellRotationY = true;

    [Header("Pre-Clear Feedback")]
    [Tooltip("Selection mode: Single fixed animation or Random from list.")]
    public PreClearSelectionMode preClearSelectionMode = PreClearSelectionMode.Single;

    [Tooltip("Single pre-clear animation used when selection mode is Single (also acts as fallback).")]
    public PreClearAnimationSO preClearAnimation;

    [Tooltip("Pool of pre-clear animations randomly chosen when selection mode is RandomFromList.")]
    public PreClearAnimationSO[] preClearAnimationPool;

    [Header("Placement Feedback")]
    [Tooltip("Selection mode: Single fixed animation or Random from list.")]
    public PlacementAnimationSelectionMode placementAnimationSelectionMode = PlacementAnimationSelectionMode.Single;

    [Tooltip("Single placement animation used when selection mode is Single (also acts as fallback).")]
    public PlacementAnimationSO placementAnimation;

    [Tooltip("Pool of placement animations randomly chosen when selection mode is RandomFromList.")]
    public PlacementAnimationSO[] placementAnimationPool;

    [Tooltip("Custom particle system effects spawned at cell positions and exposed edges when blocks of this type are placed.")]
    public PlacementVFXSO placementVFX;

    [Tooltip("Sound played when placing blocks.")]
    public SoundFXType placeSound = SoundFXType.BlockPlace;

    [Header("Board Idle Feedback")]
    [Tooltip("Optional profile controlling ambient micro-fidgets, neighbor glances, drag-look, and lazy waves for blocks sitting idle on the board.")]
    public BoardIdleProfileSO boardIdleProfile;

    [Header("=== 1. Signature Clear Combos (Theme Exclusive) ===")]
    [Tooltip("Cohesive signature combos combining cell animation, compatible wave staggers, and sweepers with custom prop prefabs. 100% synchrony guaranteed.")]
    public SignatureClearCombo[] signatureCombos;

    [Header("=== 2. Generic Clears Integration ===")]
    [Tooltip("If true, occasionally mixes in universal animations (Jelly, SquashLaunch...) with universal wave patterns.")]
    public bool allowGenericClears = true;

    [Range(0f, 1f)]
    [Tooltip("Probability of triggering a theme signature combo vs generic clear (0.7 = 70% signature, 30% generic).")]
    public float signatureChance = 0.7f;

    [Tooltip("Shared database of generic animations and staggers. Inherited across all themes.")]
    public ClearFeedbackDatabaseSO globalClearDatabase;

    [Header("=== 3. Fallbacks & Legacy ===")]
    [Tooltip("Single clear stagger wave rhythm used as fallback.")]
    public ClearStaggerSO clearStagger;

    [FormerlySerializedAs("clearAnimation")]
    [FormerlySerializedAs("signatureAnimation")]
    [Tooltip("Fallback clear animation if no combos are configured.")]
    public ClearAnimationSO fallbackClearAnimation;

    // Backwards-compatibility properties
    public ClearAnimationSO clearAnimation => fallbackClearAnimation;
    public ClearAnimationSO signatureAnimation => fallbackClearAnimation;

    [Tooltip("Particle VFX spawned when lines of this block type are cleared.")]
    public GameObject clearVFX;

    [Tooltip("Sound played when clearing lines.")]
    public SoundFXType clearSound = SoundFXType.LineClear;

    [Header("Explosion Audio Feedback")]
    [Tooltip("Custom audio clip played when individual cells of this block type explode. If null, falls back to explosionSoundType.")]
    public AudioClip explosionSound;

    [Tooltip("Volume multiplier for cell explosion sound.")]
    [Range(0f, 1f)] public float explosionSoundVolume = 0.8f;

    /// <summary>
    /// Resolves a coordinated 4-element tuple (ClearAnimationSO, ClearStaggerSO, ClearSweeperBase, GameObject) for line clearing.
    /// Guarantees that sweepers always run with compatible staggers and proper 3D prop prefabs.
    /// </summary>
    public void ResolveClearFeedback(
        out ClearAnimationSO chosenAnim,
        out ClearStaggerSO chosenStagger,
        out ClearSweeperBase chosenSweeper,
        out GameObject chosenPropPrefab)
    {
        ResolveClearFeedback(ClearLineAxis.Horizontal, out chosenAnim, out chosenStagger, out chosenSweeper, out chosenPropPrefab);
    }

    /// <summary>
    /// Resolves coordinated clear feedback constrained to the specified board line axis.
    /// </summary>
    public void ResolveClearFeedback(
        ClearLineAxis axis,
        out ClearAnimationSO chosenAnim,
        out ClearStaggerSO chosenStagger,
        out ClearSweeperBase chosenSweeper,
        out GameObject chosenPropPrefab)
    {
        ResolveClearFeedbackInternal(
            axis,
            out chosenAnim,
            out chosenStagger,
            out chosenSweeper,
            out chosenPropPrefab,
            out _,
            out _);
    }

    /// <summary>
    /// Resolves clear feedback for row and column clears, filtering directional props per axis
    /// while preserving cross-clear visual unity when a selected prop supports both axes.
    /// </summary>
    public void ResolveClearMoveFeedback(
        bool hasRows,
        bool hasCols,
        out ResolvedClearFeedback rowFeedback,
        out ResolvedClearFeedback colFeedback)
    {
        if (!hasRows && !hasCols)
        {
            rowFeedback = default;
            colFeedback = default;
            return;
        }

        if (hasRows && !hasCols)
        {
            ResolveClearFeedbackInternal(
                ClearLineAxis.Horizontal,
                out var anim,
                out var stagger,
                out var sweeper,
                out var prefab,
                out _,
                out _);
            rowFeedback = new ResolvedClearFeedback(anim, stagger, sweeper, prefab);
            colFeedback = rowFeedback;
            return;
        }

        if (!hasRows)
        {
            ResolveClearFeedbackInternal(
                ClearLineAxis.Vertical,
                out var anim,
                out var stagger,
                out var sweeper,
                out var prefab,
                out _,
                out _);
            colFeedback = new ResolvedClearFeedback(anim, stagger, sweeper, prefab);
            rowFeedback = colFeedback;
            return;
        }

        ResolveClearFeedbackInternal(
            ClearLineAxis.Horizontal,
            out var rAnim,
            out var rStagger,
            out var rSweeper,
            out var rPrefab,
            out var rCombo,
            out var rSweeperOpt);
        rowFeedback = new ResolvedClearFeedback(rAnim, rStagger, rSweeper, rPrefab);

        bool rReverse = rStagger != null && rStagger.IsReverseSweep;
        SweepDirectionMask verticalDirIfReused = SweeperOption.ToDirectionFlag(ClearLineAxis.Vertical, rReverse);

        if (rSweeperOpt == null || rSweeperOpt.SupportsDirection(verticalDirIfReused))
        {
            colFeedback = rowFeedback;
            return;
        }

        if (rCombo != null && rCombo.TryResolveForAxis(
                ClearLineAxis.Vertical,
                clearStagger,
                out var cStaggerSameCombo,
                out var cOptSameCombo))
        {
            colFeedback = new ResolvedClearFeedback(
                rAnim,
                cStaggerSameCombo ?? clearStagger,
                cOptSameCombo?.sweeper,
                cOptSameCombo?.GetRandomPrefab());
            return;
        }

        ResolveClearFeedbackInternal(
            ClearLineAxis.Vertical,
            out var cAnim,
            out var cStagger,
            out var cSweeper,
            out var cPrefab,
            out _,
            out _);
        colFeedback = new ResolvedClearFeedback(cAnim, cStagger, cSweeper, cPrefab);
    }

    /// <summary>
    /// Backwards-compatibility overload without sweeper and prop parameters.
    /// </summary>
    public void ResolveClearFeedback(out ClearAnimationSO chosenAnim, out ClearStaggerSO chosenStagger)
    {
        ResolveClearFeedback(out chosenAnim, out chosenStagger, out _, out _);
    }

    private void ResolveClearFeedbackInternal(
        ClearLineAxis axis,
        out ClearAnimationSO chosenAnim,
        out ClearStaggerSO chosenStagger,
        out ClearSweeperBase chosenSweeper,
        out GameObject chosenPropPrefab,
        out SignatureClearCombo chosenCombo,
        out SweeperOption chosenSweeperOption)
    {
        chosenCombo = null;
        chosenSweeperOption = null;

        SignatureClearCombo compatibleCombo = PickWeightedComboForAxis(axis);
        bool playSignature = compatibleCombo != null && (!allowGenericClears || UnityEngine.Random.value < signatureChance);

        if (playSignature && compatibleCombo.TryResolveForAxis(axis, clearStagger, out chosenStagger, out chosenSweeperOption))
        {
            chosenCombo = compatibleCombo;
            chosenAnim = compatibleCombo.animation != null ? compatibleCombo.animation : fallbackClearAnimation;
            chosenSweeper = chosenSweeperOption?.sweeper;
            chosenPropPrefab = chosenSweeperOption?.GetRandomPrefab();
        }
        else
        {
            if (globalClearDatabase != null)
            {
                chosenAnim = globalClearDatabase.GetRandomGenericAnimation();
                chosenStagger = globalClearDatabase.GetRandomGenericStagger();
            }
            else
            {
                chosenAnim = fallbackClearAnimation;
                chosenStagger = clearStagger;
            }
            chosenSweeper = null;
            chosenPropPrefab = null;
        }

        // Safety fallback against nulls
        if (chosenAnim == null) chosenAnim = fallbackClearAnimation;
        if (chosenStagger == null) chosenStagger = clearStagger;
    }

    private SignatureClearCombo PickWeightedComboForAxis(ClearLineAxis axis)
    {
        if (signatureCombos == null || signatureCombos.Length == 0) return null;

        int totalWeight = 0;
        for (int i = 0; i < signatureCombos.Length; i++)
        {
            SignatureClearCombo combo = signatureCombos[i];
            if (combo != null && combo.SupportsAxis(axis, clearStagger))
            {
                totalWeight += Mathf.Max(1, combo.weight);
            }
        }

        if (totalWeight <= 0) return null;

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int accumulated = 0;
        for (int i = 0; i < signatureCombos.Length; i++)
        {
            SignatureClearCombo combo = signatureCombos[i];
            if (combo != null && combo.SupportsAxis(axis, clearStagger))
            {
                accumulated += Mathf.Max(1, combo.weight);
                if (roll < accumulated)
                {
                    return combo;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves the active pre-clear animation according to the configured selection mode.
    /// Falls back to preClearAnimation if the pool is empty or invalid.
    /// </summary>
    public PreClearAnimationSO GetPreClearAnimation()
    {
        if (preClearSelectionMode == PreClearSelectionMode.RandomFromList && 
            preClearAnimationPool != null && preClearAnimationPool.Length > 0)
        {
            int randomIndex = UnityEngine.Random.Range(0, preClearAnimationPool.Length);
            if (preClearAnimationPool[randomIndex] != null)
            {
                return preClearAnimationPool[randomIndex];
            }
        }
        return preClearAnimation;
    }

    /// <summary>
    /// Resolves the placement animation for one placed piece. Null pool entries are ignored,
    /// and placementAnimation is used as the fallback when the pool has no valid entries.
    /// </summary>
    public PlacementAnimationSO GetPlacementAnimation()
    {
        if (placementAnimationSelectionMode != PlacementAnimationSelectionMode.RandomFromList ||
            placementAnimationPool == null || placementAnimationPool.Length == 0)
        {
            return placementAnimation;
        }

        int validCount = 0;
        for (int i = 0; i < placementAnimationPool.Length; i++)
        {
            if (placementAnimationPool[i] != null)
            {
                validCount++;
            }
        }

        if (validCount == 0)
        {
            return placementAnimation;
        }

        int selectedValidIndex = UnityEngine.Random.Range(0, validCount);
        for (int i = 0; i < placementAnimationPool.Length; i++)
        {
            PlacementAnimationSO candidate = placementAnimationPool[i];
            if (candidate == null)
            {
                continue;
            }

            if (selectedValidIndex == 0)
            {
                return candidate;
            }

            selectedValidIndex--;
        }

        return placementAnimation;
    }

    /// <summary>
    /// Resolves the fallback clear stagger rhythm.
    /// </summary>
    public ClearStaggerSO GetClearStagger()
    {
        return clearStagger;
    }

    public GameObject GetPrefab(int variantId)
    {
        if (variants == null) return null;
        for (int i = 0; i < variants.Length; i++)
        {
            if (variants[i].variantId == variantId)
            {
                return variants[i].prefab;
            }
        }
        return variants.Length > 0 ? variants[0].prefab : null;
    }
}
