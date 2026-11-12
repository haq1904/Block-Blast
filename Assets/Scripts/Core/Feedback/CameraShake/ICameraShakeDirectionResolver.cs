using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Contract for resolving directional impulse vectors from feedback configuration.
    /// </summary>
    public interface ICameraShakeDirectionResolver
    {
        Vector3 Resolve(Vector3 configuredDirection, bool useRandomDirection);
    }
}
