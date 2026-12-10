using System;
using UnityEngine;

/// <summary>
/// Identifies the board axis of a cleared line.
/// </summary>
public enum ClearLineAxis
{
    Horizontal = 0,
    Vertical = 1
}

/// <summary>
/// Bitmask of world-space line sweep travel directions allowed for a sweeper prop.
/// Only atomic bit flags are defined so Unity's EnumFlagsField Inspector renders cleanly without duplicate composite entries.
/// </summary>
[Flags]
public enum SweepDirectionMask
{
    None = 0,
    LeftToRight = 1 << 0,
    RightToLeft = 1 << 1,
    BottomToTop = 1 << 2,
    TopToBottom = 1 << 3
}

/// <summary>
/// Configures a sweeper motion profile along with a pool of theme-specific 3D prop prefabs.
/// Adheres strictly to visual_effects.md and architecture.md.
/// </summary>
[Serializable]
public class SweeperOption
{
    public const SweepDirectionMask HorizontalDirections =
        SweepDirectionMask.LeftToRight | SweepDirectionMask.RightToLeft;

    public const SweepDirectionMask VerticalDirections =
        SweepDirectionMask.BottomToTop | SweepDirectionMask.TopToBottom;

    public const SweepDirectionMask AllDirections =
        HorizontalDirections | VerticalDirections;

    [Tooltip("Optional variant identifier or display name (e.g. 'Boomerang Bone', 'Tennis Ball').")]
    public string variantId;

    [Tooltip("Motion choreography profile (Chop & Drag, Spin & Cut, etc.).")]
    public ClearSweeperBase sweeper;

    [Tooltip("List of theme-specific 3D prop prefabs for this sweeper (e.g. Axe variations, Saw variations). One is picked randomly.")]
    public GameObject[] propPrefabs;

    [Tooltip("Allowed sweep travel directions for this prop. Unchecked directions will skip this prop or pick a matching stagger.")]
    public SweepDirectionMask allowedDirections = AllDirections;

    [Range(0, 100)]
    [Tooltip("Selection percentage for this sweeper within the combo. Values are normalized against the total positive weight.")]
    public int weightPercent = 100;

    public static SweepDirectionMask ToDirectionFlag(ClearLineAxis axis, bool isReverseSweep)
    {
        if (axis == ClearLineAxis.Horizontal)
        {
            return isReverseSweep ? SweepDirectionMask.RightToLeft : SweepDirectionMask.LeftToRight;
        }

        return isReverseSweep ? SweepDirectionMask.TopToBottom : SweepDirectionMask.BottomToTop;
    }

    public bool SupportsDirection(SweepDirectionMask directionMask)
    {
        return (allowedDirections & directionMask) != 0;
    }

    public GameObject GetRandomPrefab()
    {
        if (propPrefabs == null || propPrefabs.Length == 0) return null;
        return propPrefabs[UnityEngine.Random.Range(0, propPrefabs.Length)];
    }
}

/// <summary>
/// Cohesive signature combo tying 1 cell animation, compatible wave staggers, and sweepers with custom prop prefabs.
/// Guarantees that directional sweepers always run with compatible directional staggers.
/// </summary>
[Serializable]
public class SignatureClearCombo
{
    [Tooltip("Identifier for this combo in Inspector (e.g. 'Axe Serpentine Chop', 'SawBlade Rotary Cut').")]
    public string comboName;

    [Tooltip("Cell explosion animation executed on each block (flash, compression, tremor, theme debris).")]
    public ClearAnimationSO animation;

    [Tooltip("Pool of compatible wave stagger rhythms randomly chosen for this combo (e.g. SequentialForward, SequentialBackward).")]
    public ClearStaggerSO[] staggers;

    [Tooltip("Pool of compatible sweepers, each with its own list of theme prop prefabs.")]
    public SweeperOption[] sweepers;

    [Range(1, 100)]
    [Tooltip("Relative probability weight when choosing between signature combos.")]
    public int weight = 10;

    public ClearStaggerSO GetRandomStagger()
    {
        if (staggers == null || staggers.Length == 0) return null;
        return staggers[UnityEngine.Random.Range(0, staggers.Length)];
    }

    public SweeperOption GetRandomSweeperOption()
    {
        return PickSweeperOption(SweeperOption.AllDirections, applyDirectionFilter: false);
    }

    public SweepDirectionMask GetAvailableStaggerDirections(ClearLineAxis axis, ClearStaggerSO fallbackStagger = null)
    {
        SweepDirectionMask available = SweepDirectionMask.None;
        if (staggers != null)
        {
            for (int i = 0; i < staggers.Length; i++)
            {
                ClearStaggerSO stagger = staggers[i];
                if (stagger == null) continue;
                available |= SweeperOption.ToDirectionFlag(axis, stagger.IsReverseSweep);
            }
        }

        if (available != SweepDirectionMask.None)
        {
            return available;
        }

        bool fallbackReverse = fallbackStagger != null && fallbackStagger.IsReverseSweep;
        return SweeperOption.ToDirectionFlag(axis, fallbackReverse);
    }

    public bool HasPositiveWeightSweeper()
    {
        if (sweepers == null) return false;
        for (int i = 0; i < sweepers.Length; i++)
        {
            SweeperOption option = sweepers[i];
            if (option != null && option.weightPercent > 0)
            {
                return true;
            }
        }

        return false;
    }

    public bool SupportsAxis(ClearLineAxis axis, ClearStaggerSO fallbackStagger = null)
    {
        if (sweepers == null || sweepers.Length == 0)
        {
            return true;
        }

        SweepDirectionMask availableDirections = GetAvailableStaggerDirections(axis, fallbackStagger);
        if (availableDirections == SweepDirectionMask.None)
        {
            return false;
        }

        bool requirePositiveWeight = HasPositiveWeightSweeper();
        for (int i = 0; i < sweepers.Length; i++)
        {
            SweeperOption option = sweepers[i];
            if (option == null) continue;
            if (requirePositiveWeight && option.weightPercent <= 0) continue;
            if (option.SupportsDirection(availableDirections))
            {
                return true;
            }
        }

        return false;
    }

    public SweeperOption GetRandomSweeperOptionForDirections(SweepDirectionMask availableDirections)
    {
        if (availableDirections == SweepDirectionMask.None)
        {
            return null;
        }

        return PickSweeperOption(availableDirections, applyDirectionFilter: true);
    }

    public ClearStaggerSO GetRandomStaggerForDirections(
        ClearLineAxis axis,
        SweepDirectionMask allowedMask,
        ClearStaggerSO fallbackStagger = null)
    {
        if (staggers != null && allowedMask != SweepDirectionMask.None)
        {
            int matchCount = 0;
            for (int i = 0; i < staggers.Length; i++)
            {
                ClearStaggerSO stagger = staggers[i];
                if (stagger == null) continue;
                SweepDirectionMask dir = SweeperOption.ToDirectionFlag(axis, stagger.IsReverseSweep);
                if ((allowedMask & dir) != 0)
                {
                    matchCount++;
                }
            }

            if (matchCount > 0)
            {
                int pickIndex = UnityEngine.Random.Range(0, matchCount);
                for (int i = 0; i < staggers.Length; i++)
                {
                    ClearStaggerSO stagger = staggers[i];
                    if (stagger == null) continue;
                    SweepDirectionMask dir = SweeperOption.ToDirectionFlag(axis, stagger.IsReverseSweep);
                    if ((allowedMask & dir) == 0) continue;
                    if (pickIndex == 0) return stagger;
                    pickIndex--;
                }
            }
        }

        if (fallbackStagger != null)
        {
            SweepDirectionMask fallbackDir = SweeperOption.ToDirectionFlag(axis, fallbackStagger.IsReverseSweep);
            if ((allowedMask & fallbackDir) != 0)
            {
                return fallbackStagger;
            }
        }

        return GetRandomStagger() ?? fallbackStagger;
    }

    public bool TryResolveForAxis(
        ClearLineAxis axis,
        ClearStaggerSO fallbackStagger,
        out ClearStaggerSO chosenStagger,
        out SweeperOption chosenSweeperOption)
    {
        if (sweepers == null || sweepers.Length == 0)
        {
            chosenSweeperOption = null;
            chosenStagger = GetRandomStagger() ?? fallbackStagger;
            return true;
        }

        SweepDirectionMask availableDirections = GetAvailableStaggerDirections(axis, fallbackStagger);
        chosenSweeperOption = GetRandomSweeperOptionForDirections(availableDirections);
        if (chosenSweeperOption == null)
        {
            chosenStagger = null;
            return false;
        }

        chosenStagger = GetRandomStaggerForDirections(axis, chosenSweeperOption.allowedDirections, fallbackStagger);
        return true;
    }

    private SweeperOption PickSweeperOption(SweepDirectionMask directionFilter, bool applyDirectionFilter)
    {
        if (sweepers == null || sweepers.Length == 0) return null;

        bool hasAnyPositiveInCombo = false;
        int totalWeight = 0;
        int compatibleCount = 0;

        for (int i = 0; i < sweepers.Length; i++)
        {
            SweeperOption option = sweepers[i];
            if (option == null) continue;
            if (option.weightPercent > 0)
            {
                hasAnyPositiveInCombo = true;
            }

            if (applyDirectionFilter && !option.SupportsDirection(directionFilter))
            {
                continue;
            }

            compatibleCount++;
            if (option.weightPercent > 0)
            {
                totalWeight += option.weightPercent;
            }
        }

        if (compatibleCount == 0) return null;

        if (totalWeight > 0)
        {
            int roll = UnityEngine.Random.Range(0, totalWeight);
            int accumulatedWeight = 0;
            for (int i = 0; i < sweepers.Length; i++)
            {
                SweeperOption option = sweepers[i];
                if (option == null || option.weightPercent <= 0) continue;
                if (applyDirectionFilter && !option.SupportsDirection(directionFilter)) continue;

                accumulatedWeight += option.weightPercent;
                if (roll < accumulatedWeight)
                {
                    return option;
                }
            }
        }

        // Fallback: Only pick uniformly among compatible zero-weight options when no option in the combo has positive weight.
        if (hasAnyPositiveInCombo) return null;

        int pickIndex = UnityEngine.Random.Range(0, compatibleCount);
        for (int i = 0; i < sweepers.Length; i++)
        {
            SweeperOption option = sweepers[i];
            if (option == null) continue;
            if (applyDirectionFilter && !option.SupportsDirection(directionFilter)) continue;

            if (pickIndex == 0) return option;
            pickIndex--;
        }

        return null;
    }
}
