using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "RandomScatterWorldStagger", menuName = "BlockBlast/World Decor/Staggers/Random Scatter")]
    public sealed class RandomScatterWorldStaggerSO : WorldStaggerSO
    {
        [Min(0f)] [SerializeField] private float _baseSpreadDuration = 0.32f;
        [Min(0f)] [SerializeField] private float _jitterDuration = 0.08f;

        public void Configure(float baseSpreadDuration, float jitterDuration)
        {
            _baseSpreadDuration = Mathf.Max(0f, baseSpreadDuration);
            _jitterDuration = Mathf.Max(0f, jitterDuration);
        }

        public override float CalculateDelay(
            Vector3 actorWorldPos,
            Vector3 epicenterWorldPos,
            int orderIndex,
            int totalSelected)
        {
            float baseT = totalSelected > 1 ? (float)orderIndex / (totalSelected - 1) : 0f;
            int hash = Mathf.Abs(Mathf.RoundToInt(actorWorldPos.x * 37f + actorWorldPos.z * 73f) + orderIndex * 19);
            float jitter01 = (hash % 101) * 0.01f;
            return baseT * _baseSpreadDuration + jitter01 * _jitterDuration;
        }
    }
}
