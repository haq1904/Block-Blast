using System;

namespace CubePuzzle3DPlayerData.WorldCustomization.Domain;

public interface IWorldCustomizationClock
{
    long UtcNowUnixSeconds { get; }
}

public sealed class SystemWorldCustomizationClock : IWorldCustomizationClock
{
    public long UtcNowUnixSeconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
