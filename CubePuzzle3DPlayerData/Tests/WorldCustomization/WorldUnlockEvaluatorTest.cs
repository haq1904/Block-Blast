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
}
