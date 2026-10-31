using System.Linq;
using System.Reflection;
using CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using CubePuzzle3DPlayerData.WorldCustomization.Endpoints;
using NUnit.Framework;

namespace CubePuzzle3DPlayerData.Tests.WorldCustomization;

[TestFixture]
public sealed class WorldCustomizationModuleCompositionTest
{
    [Test]
    public void PublicConstructor_IsUniqueAndAcceptsClock()
    {
        var constructors = typeof(WorldCustomizationModule)
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        Assert.That(constructors, Has.Length.EqualTo(1));
        Assert.That(
            constructors[0].GetParameters()
                .Select(parameter => parameter.ParameterType),
            Does.Contain(typeof(IWorldCustomizationClock)));
    }
}
