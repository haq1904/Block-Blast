using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldUnlockEvaluatorTest
{
    [Test]
    public void Evaluate_ZeroRequirements_ReturnsEligible()
    {
        var def = new WorldCustomizationServerDefinition("default", 1, true, new List<WorldCustomizationServerRequirement>());
        var progress = PlayerProgressSnapshot.CreateZero();

        var (isEligible, requirements) = WorldUnlockEvaluator.Evaluate(def, progress);

        Assert.That(isEligible, Is.True);
        Assert.That(requirements, Is.Empty);
    }

    [Test]
    public void Evaluate_AllRequirementsMet_ReturnsEligible()
    {
        var reqs = new List<WorldCustomizationServerRequirement>
        {
            new("score_100", "player.best_score", 100),
            new("games_5", "player.games_played", 5)
        };
        var def = new WorldCustomizationServerDefinition("nature", 1, true, reqs);

        var metrics = new Dictionary<string, long>
        {
            ["player.best_score"] = 150,
            ["player.games_played"] = 5
        };
        var progress = new PlayerProgressSnapshot(10, metrics);

        var (isEligible, requirements) = WorldUnlockEvaluator.Evaluate(def, progress);

        Assert.That(isEligible, Is.True);
        Assert.That(requirements.Count, Is.EqualTo(2));
        Assert.That(requirements[0].IsCompleted, Is.True);
        Assert.That(requirements[1].IsCompleted, Is.True);
    }

    [Test]
    public void Evaluate_PartialRequirementsMet_ReturnsNotEligible()
    {
        var reqs = new List<WorldCustomizationServerRequirement>
        {
            new("score_100", "player.best_score", 100),
            new("games_5", "player.games_played", 5)
        };
        var def = new WorldCustomizationServerDefinition("nature", 1, true, reqs);

        var metrics = new Dictionary<string, long>
        {
            ["player.best_score"] = 50,
            ["player.games_played"] = 10
        };
        var progress = new PlayerProgressSnapshot(10, metrics);

        var (isEligible, requirements) = WorldUnlockEvaluator.Evaluate(def, progress);

        Assert.That(isEligible, Is.False);
        Assert.That(requirements[0].IsCompleted, Is.False);
        Assert.That(requirements[1].IsCompleted, Is.True);
    }

    [Test]
    public void Evaluate_ExtendedClearMetrics_EvaluatesCorrectly()
    {
        var reqs = new List<WorldCustomizationServerRequirement>
        {
            new("all_clear_2", "player.all_clear_count", 2),
            new("multi_10", "player.multi_line_clear_count", 10),
            new("max_single_4", "player.max_single_clear_lines", 4)
        };
        var def = new WorldCustomizationServerDefinition("toy_arena", 3, true, reqs);

        var metrics = new Dictionary<string, long>
        {
            ["player.all_clear_count"] = 2,
            ["player.multi_line_clear_count"] = 12,
            ["player.max_single_clear_lines"] = 4
        };
        var progress = new PlayerProgressSnapshot(15, metrics);

        var (isEligible, requirements) = WorldUnlockEvaluator.Evaluate(def, progress);

        Assert.That(isEligible, Is.True);
        Assert.That(requirements.Count, Is.EqualTo(3));
        Assert.That(requirements[0].IsCompleted, Is.True);
        Assert.That(requirements[1].IsCompleted, Is.True);
        Assert.That(requirements[2].IsCompleted, Is.True);
    }
}
