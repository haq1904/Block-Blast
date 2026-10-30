using System;
using System.Collections.Generic;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public static class WorldUnlockEvaluator
{
    public static (bool IsEligible, List<WorldRequirementItemContract> Requirements) Evaluate(
        WorldCustomizationServerDefinition definition,
        PlayerProgressSnapshot progress)
    {
        if (definition.Requirements == null || definition.Requirements.Count == 0)
        {
            return (true, new List<WorldRequirementItemContract>());
        }

        bool allCompleted = true;
        var requirementItems = new List<WorldRequirementItemContract>(definition.Requirements.Count);

        for (int i = 0; i < definition.Requirements.Count; i++)
        {
            var req = definition.Requirements[i];
            progress.TryGetValue(req.ProgressSourceId, out long currentValue);
            bool isCompleted = currentValue >= req.TargetValue;
            if (!isCompleted)
            {
                allCompleted = false;
            }

            requirementItems.Add(new WorldRequirementItemContract
            {
                RequirementId = req.RequirementId,
                CurrentValue = currentValue,
                TargetValue = req.TargetValue,
                IsCompleted = isCompleted
            });
        }

        return (allCompleted, requirementItems);
    }
}
