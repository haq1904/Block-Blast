using NUnit.Framework;
using UnityEngine;

public class SignatureClearComboTest
{
    [Test]
    public void GetRandomSweeperOption_ReturnsNull_WhenArrayIsNullOrEmpty()
    {
        var combo = new SignatureClearCombo();

        combo.sweepers = null;
        Assert.IsNull(combo.GetRandomSweeperOption());

        combo.sweepers = new SweeperOption[0];
        Assert.IsNull(combo.GetRandomSweeperOption());
    }

    [Test]
    public void GetRandomSweeperOption_ReturnsOnlyOption_WhenSingleOptionHasPositiveWeight()
    {
        var combo = new SignatureClearCombo();
        var opt = new SweeperOption { variantId = "single", weightPercent = 50 };
        combo.sweepers = new[] { opt };

        Assert.AreSame(opt, combo.GetRandomSweeperOption());
    }

    [Test]
    public void GetRandomSweeperOption_SkipsZeroWeightOption_WhenPositiveOptionExists()
    {
        var combo = new SignatureClearCombo();
        var zeroOpt = new SweeperOption { variantId = "zero", weightPercent = 0 };
        var posOpt = new SweeperOption { variantId = "pos", weightPercent = 30 };
        combo.sweepers = new[] { zeroOpt, posOpt };

        for (int i = 0; i < 50; i++)
        {
            var selected = combo.GetRandomSweeperOption();
            Assert.AreSame(posOpt, selected);
        }
    }

    [Test]
    public void GetRandomSweeperOption_FallsBackToNonNullOption_WhenAllWeightsAreZero()
    {
        var combo = new SignatureClearCombo();
        var zeroOpt1 = new SweeperOption { variantId = "zero1", weightPercent = 0 };
        var zeroOpt2 = new SweeperOption { variantId = "zero2", weightPercent = 0 };
        combo.sweepers = new[] { zeroOpt1, zeroOpt2 };

        var selected = combo.GetRandomSweeperOption();
        Assert.IsNotNull(selected);
        Assert.IsTrue(selected == zeroOpt1 || selected == zeroOpt2);
    }

    [Test]
    public void GetRandomSweeperOption_ApproximatesConfiguredRatio_WithDeterministicSeed()
    {
        var combo = new SignatureClearCombo();
        var optA = new SweeperOption { variantId = "optA", weightPercent = 20 };
        var optB = new SweeperOption { variantId = "optB", weightPercent = 80 };
        combo.sweepers = new[] { optA, optB };

        Random.State previousState = Random.state;
        try
        {
            Random.InitState(12345);
            int countA = 0;
            int totalIterations = 2000;

            for (int i = 0; i < totalIterations; i++)
            {
                var selected = combo.GetRandomSweeperOption();
                if (selected == optA)
                {
                    countA++;
                }
            }

            float ratioA = (float)countA / totalIterations;
            // 20% expected, tolerance of +/- 5% (0.15 to 0.25)
            Assert.AreEqual(0.20f, ratioA, 0.05f);
        }
        finally
        {
            Random.state = previousState;
        }
    }

    [Test]
    public void GetRandomSweeperOption_IgnoresNullEntries()
    {
        var combo = new SignatureClearCombo();

        combo.sweepers = new SweeperOption[] { null, null };
        Assert.IsNull(combo.GetRandomSweeperOption());

        var validOpt = new SweeperOption { variantId = "valid", weightPercent = 100 };
        combo.sweepers = new SweeperOption[] { null, validOpt, null };
        Assert.AreSame(validOpt, combo.GetRandomSweeperOption());
    }

    [Test]
    public void TryResolveForAxis_Horizontal_SelectsHorizontalOnlySweeper_AndMatchingStagger()
    {
        var forward = ScriptableObject.CreateInstance<SequentialForwardStaggerSO>();
        var backward = ScriptableObject.CreateInstance<SequentialBackwardStaggerSO>();
        try
        {
            var chickenOpt = new SweeperOption
            {
                variantId = "smoked_chicken_leg",
                allowedDirections = SweeperOption.HorizontalDirections,
                weightPercent = 100
            };

            var combo = new SignatureClearCombo
            {
                comboName = "Pet Fetch",
                staggers = new ClearStaggerSO[] { forward, backward },
                sweepers = new[] { chickenOpt }
            };

            Assert.IsTrue(combo.SupportsAxis(ClearLineAxis.Horizontal));

            bool sawForward = false;
            bool sawBackward = false;
            Random.State previousState = Random.state;
            try
            {
                Random.InitState(42);
                for (int i = 0; i < 40; i++)
                {
                    Assert.IsTrue(combo.TryResolveForAxis(ClearLineAxis.Horizontal, null, out var stagger, out var opt));
                    Assert.AreSame(chickenOpt, opt);
                    if (stagger == forward) sawForward = true;
                    if (stagger == backward) sawBackward = true;
                }
            }
            finally
            {
                Random.state = previousState;
            }

            Assert.IsTrue(sawForward);
            Assert.IsTrue(sawBackward);
        }
        finally
        {
            Object.DestroyImmediate(forward);
            Object.DestroyImmediate(backward);
        }
    }

    [Test]
    public void TryResolveForAxis_SingleDirection_SelectsOnlyMatchingStagger()
    {
        var forward = ScriptableObject.CreateInstance<SequentialForwardStaggerSO>();
        var backward = ScriptableObject.CreateInstance<SequentialBackwardStaggerSO>();
        try
        {
            var opt = new SweeperOption
            {
                variantId = "directional_prop",
                allowedDirections = SweepDirectionMask.LeftToRight,
                weightPercent = 100
            };

            var combo = new SignatureClearCombo
            {
                staggers = new ClearStaggerSO[] { forward, backward },
                sweepers = new[] { opt }
            };

            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(combo.TryResolveForAxis(ClearLineAxis.Horizontal, null, out var stagger, out _));
                Assert.AreSame(forward, stagger);
            }

            opt.allowedDirections = SweepDirectionMask.RightToLeft;
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(combo.TryResolveForAxis(ClearLineAxis.Horizontal, null, out var stagger, out _));
                Assert.AreSame(backward, stagger);
            }

            opt.allowedDirections = SweepDirectionMask.BottomToTop;
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(combo.TryResolveForAxis(ClearLineAxis.Vertical, null, out var stagger, out _));
                Assert.AreSame(forward, stagger);
            }

            opt.allowedDirections = SweepDirectionMask.TopToBottom;
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(combo.TryResolveForAxis(ClearLineAxis.Vertical, null, out var stagger, out _));
                Assert.AreSame(backward, stagger);
            }
        }
        finally
        {
            Object.DestroyImmediate(forward);
            Object.DestroyImmediate(backward);
        }
    }

    [Test]
    public void TryResolveForAxis_Vertical_SkipsHorizontalOnlySweeper_AndDoesNotFallbackToZeroWeightDisabledOptions()
    {
        var forward = ScriptableObject.CreateInstance<SequentialForwardStaggerSO>();
        var backward = ScriptableObject.CreateInstance<SequentialBackwardStaggerSO>();
        try
        {
            var chickenOpt = new SweeperOption
            {
                variantId = "smoked_chicken_leg",
                allowedDirections = SweeperOption.HorizontalDirections,
                weightPercent = 100
            };
            var disabledAllDirOpt = new SweeperOption
            {
                variantId = "tennis_ball",
                allowedDirections = SweeperOption.AllDirections,
                weightPercent = 0
            };

            var combo = new SignatureClearCombo
            {
                comboName = "Pet Fetch",
                staggers = new ClearStaggerSO[] { forward, backward },
                sweepers = new[] { chickenOpt, disabledAllDirOpt }
            };

            Assert.IsTrue(combo.SupportsAxis(ClearLineAxis.Horizontal));
            Assert.IsFalse(combo.SupportsAxis(ClearLineAxis.Vertical));

            Assert.IsFalse(combo.TryResolveForAxis(ClearLineAxis.Vertical, null, out var stagger, out var opt));
            Assert.IsNull(stagger);
            Assert.IsNull(opt);
        }
        finally
        {
            Object.DestroyImmediate(forward);
            Object.DestroyImmediate(backward);
        }
    }

    [Test]
    public void ResolveClearMoveFeedback_CrossClear_SwitchesVerticalToCompatibleCombo_WhenHorizontalIsRestricted()
    {
        var blockType = ScriptableObject.CreateInstance<BlockTypeSO>();
        var forward = ScriptableObject.CreateInstance<SequentialForwardStaggerSO>();
        var backward = ScriptableObject.CreateInstance<SequentialBackwardStaggerSO>();
        var fetchAnim = ScriptableObject.CreateInstance<PetFetchClearAnimationSO>();
        var altAnim = ScriptableObject.CreateInstance<PetFetchClearAnimationSO>();
        var chickenSweeper = ScriptableObject.CreateInstance<ChickenLegFlightSweeperSO>();
        var altSweeper = ScriptableObject.CreateInstance<RollingYarnBallSweeperSO>();
        var chickenProp = new GameObject("ChickenProp");
        var altProp = new GameObject("YarnProp");
        try
        {
            var chickenCombo = new SignatureClearCombo
            {
                comboName = "Pet Fetch",
                animation = fetchAnim,
                staggers = new ClearStaggerSO[] { forward, backward },
                sweepers = new[]
                {
                    new SweeperOption
                    {
                        variantId = "smoked_chicken_leg",
                        sweeper = chickenSweeper,
                        propPrefabs = new[] { chickenProp },
                        allowedDirections = SweeperOption.HorizontalDirections,
                        weightPercent = 100
                    }
                },
                weight = 100
            };

            var verticalCombo = new SignatureClearCombo
            {
                comboName = "Yarn Ball Mayhem",
                animation = altAnim,
                staggers = new ClearStaggerSO[] { forward, backward },
                sweepers = new[]
                {
                    new SweeperOption
                    {
                        variantId = "yarn_ball",
                        sweeper = altSweeper,
                        propPrefabs = new[] { altProp },
                        allowedDirections = SweeperOption.AllDirections,
                        weightPercent = 100
                    }
                },
                weight = 1
            };

            blockType.allowGenericClears = false;
            blockType.signatureChance = 1f;
            blockType.clearStagger = forward;
            blockType.fallbackClearAnimation = altAnim;
            blockType.signatureCombos = new[] { chickenCombo, verticalCombo };

            for (int i = 0; i < 20; i++)
            {
                blockType.ResolveClearFeedback(
                    ClearLineAxis.Vertical,
                    out var vAnim,
                    out _,
                    out var vSweeper,
                    out var vProp);
                Assert.AreSame(altAnim, vAnim);
                Assert.AreSame(altSweeper, vSweeper);
                Assert.AreSame(altProp, vProp);
            }

            Random.State previousState = Random.state;
            try
            {
                Random.InitState(7);
                blockType.ResolveClearMoveFeedback(true, true, out var rowFb, out var colFb);
                Assert.AreSame(chickenSweeper, rowFb.Sweeper);
                Assert.AreSame(chickenProp, rowFb.PropPrefab);
                Assert.AreSame(altSweeper, colFb.Sweeper);
                Assert.AreSame(altProp, colFb.PropPrefab);
            }
            finally
            {
                Random.state = previousState;
            }
        }
        finally
        {
            Object.DestroyImmediate(chickenProp);
            Object.DestroyImmediate(altProp);
            Object.DestroyImmediate(chickenSweeper);
            Object.DestroyImmediate(altSweeper);
            Object.DestroyImmediate(fetchAnim);
            Object.DestroyImmediate(altAnim);
            Object.DestroyImmediate(forward);
            Object.DestroyImmediate(backward);
            Object.DestroyImmediate(blockType);
        }
    }
}
