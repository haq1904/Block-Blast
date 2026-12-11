using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    /// <summary>
    /// Stateless wave propagation strategy computing reaction start delay for each decor actor.
    /// </summary>
    public abstract class WorldStaggerSO : ScriptableObject
    {
        public abstract float CalculateDelay(
            Vector3 actorWorldPos,
            Vector3 epicenterWorldPos,
            int orderIndex,
            int totalSelected);
    }
}
