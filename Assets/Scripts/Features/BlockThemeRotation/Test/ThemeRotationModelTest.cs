using NUnit.Framework;
using UnityEngine;

[TestFixture]
public sealed class ThemeRotationModelTest
{
    private BlockTypeSO _themeA;
    private BlockTypeSO _themeB;
    private BlockTypeSO _themeC;

    [SetUp]
    public void SetUp()
    {
        _themeA = ScriptableObject.CreateInstance<BlockTypeSO>();
        _themeA.typeId = "theme_a";

        _themeB = ScriptableObject.CreateInstance<BlockTypeSO>();
        _themeB.typeId = "theme_b";

        _themeC = ScriptableObject.CreateInstance<BlockTypeSO>();
        _themeC.typeId = "theme_c";
    }

    [TearDown]
    public void TearDown()
    {
        if (_themeA != null) Object.DestroyImmediate(_themeA);
        if (_themeB != null) Object.DestroyImmediate(_themeB);
        if (_themeC != null) Object.DestroyImmediate(_themeC);
    }

    [Test]
    public void SelectInitialTheme_SelectsWeightedEntryAndStartsWithZeroRotations()
    {
        var model = new ThemeRotationModel();
        var entries = new[]
        {
            new ThemeRotationEntry { theme = _themeA, weight = 1 },
            new ThemeRotationEntry { theme = _themeB, weight = 3 }
        };

        BlockTypeSO picked = model.SelectInitialTheme(entries, _ => 2);

        Assert.AreSame(_themeB, picked);
        Assert.AreSame(_themeB, model.CurrentTheme);
        Assert.AreEqual(0, model.RotationCount);
        Assert.IsFalse(model.IsRotationPending);
    }

    [Test]
    public void SelectNextTheme_ExcludesOnlyCurrentTheme_AndAllowsPreviousThemeOnLaterRotation()
    {
        var model = new ThemeRotationModel();
        var entries = new[]
        {
            new ThemeRotationEntry { theme = _themeA, weight = 1 },
            new ThemeRotationEntry { theme = _themeB, weight = 1 }
        };

        model.SetInitialTheme(_themeA);

        // With A active and avoidImmediateRepeat = true, roll 0 must pick B
        BlockTypeSO second = model.SelectNextTheme(entries, avoidImmediateRepeat: true, _ => 0);
        Assert.AreSame(_themeB, second);
        Assert.AreEqual(1, model.RotationCount);

        // On the next rotation, A is eligible again and must be picked when B is excluded
        BlockTypeSO third = model.SelectNextTheme(entries, avoidImmediateRepeat: true, _ => 0);
        Assert.AreSame(_themeA, third);
        Assert.AreEqual(2, model.RotationCount);
    }

    [Test]
    public void SelectNextTheme_RespectsWeightsAcrossRemainingCandidates()
    {
        var model = new ThemeRotationModel();
        var entries = new[]
        {
            new ThemeRotationEntry { theme = _themeA, weight = 1 },
            new ThemeRotationEntry { theme = _themeB, weight = 1 },
            new ThemeRotationEntry { theme = _themeC, weight = 4 }
        };

        model.SetInitialTheme(_themeA);

        // Remaining totalWeight = 1 (B) + 4 (C) = 5. Roll 0 -> B, Roll 1..4 -> C.
        Assert.AreSame(_themeB, model.SelectNextTheme(entries, avoidImmediateRepeat: true, _ => 0));

        model.SetInitialTheme(_themeA);
        Assert.AreSame(_themeC, model.SelectNextTheme(entries, avoidImmediateRepeat: true, _ => 2));
    }
}
