using System;
using System.Collections.Generic;

/// <summary>
/// Pure C# domain model for selecting initial and next block themes
/// and tracking pending board all-clear rotation state.
/// </summary>
public sealed class ThemeRotationModel
{
    public BlockTypeSO CurrentTheme { get; private set; }
    public bool IsRotationPending { get; private set; }
    public int RotationCount { get; private set; }

    public void SetInitialTheme(BlockTypeSO theme)
    {
        CurrentTheme = theme;
        IsRotationPending = false;
        RotationCount = 0;
    }

    public void MarkPending()
    {
        IsRotationPending = true;
    }

    public void ClearPending()
    {
        IsRotationPending = false;
    }

    public BlockTypeSO SelectInitialTheme(IReadOnlyList<ThemeRotationEntry> entries, Func<int, int> randomRange)
    {
        BlockTypeSO picked = PickWeightedTheme(entries, excludedTheme: null, randomRange);
        SetInitialTheme(picked);
        return picked;
    }

    public BlockTypeSO SelectNextTheme(
        IReadOnlyList<ThemeRotationEntry> entries,
        bool avoidImmediateRepeat,
        Func<int, int> randomRange)
    {
        BlockTypeSO excluded = avoidImmediateRepeat ? CurrentTheme : null;
        BlockTypeSO picked = PickWeightedTheme(entries, excluded, randomRange);

        if (picked == null && excluded != null)
        {
            picked = PickWeightedTheme(entries, excludedTheme: null, randomRange);
        }

        if (picked != null)
        {
            CurrentTheme = picked;
            RotationCount++;
        }

        IsRotationPending = false;
        return picked;
    }

    private static BlockTypeSO PickWeightedTheme(
        IReadOnlyList<ThemeRotationEntry> entries,
        BlockTypeSO excludedTheme,
        Func<int, int> randomRange)
    {
        if (entries == null || entries.Count == 0 || randomRange == null)
        {
            return null;
        }

        int totalWeight = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            ThemeRotationEntry entry = entries[i];
            if (entry.theme == null || entry.theme == excludedTheme) continue;
            totalWeight += Math.Max(1, entry.weight);
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = randomRange(totalWeight);
        if (roll < 0) roll = 0;
        if (roll >= totalWeight) roll = totalWeight - 1;

        int accumulated = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            ThemeRotationEntry entry = entries[i];
            if (entry.theme == null || entry.theme == excludedTheme) continue;
            accumulated += Math.Max(1, entry.weight);
            if (roll < accumulated)
            {
                return entry.theme;
            }
        }

        return null;
    }
}
