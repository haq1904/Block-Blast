using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "DirectionalSweepWorldStagger", menuName = "BlockBlast/World Decor/Staggers/Directional Sweep")]
    public sealed class DirectionalSweepWorldStaggerSO : WorldStaggerSO
    {
        [SerializeField] private Vector2 _sweepDirectionXZ = new Vector2(1f, 0.35f);
        [Min(0.1f)] [SerializeField] private float _halfSpanMeters = 14f;
        [Min(0f)] [SerializeField] private float _sweepDuration = 0.42f;

        public void Configure(Vector2 sweepDirectionXZ, float halfSpanMeters, float sweepDuration)
        {
            _sweepDirectionXZ = sweepDirectionXZ.sqrMagnitude > 0.0001f ? sweepDirectionXZ.normalized : Vector2.right;
            _halfSpanMeters = Mathf.Max(0.1f, halfSpanMeters);
            _sweepDuration = Mathf.Max(0f, sweepDuration);
        }

        public override float CalculateDelay(
            Vector3 actorWorldPos,
            Vector3 epicenterWorldPos,
            int orderIndex,
            int totalSelected)
        {
            Vector2 dir = _sweepDirectionXZ.sqrMagnitude > 0.0001f ? _sweepDirectionXZ.normalized : Vector2.right;
            float proj = (actorWorldPos.x - epicenterWorldPos.x) * dir.x + (actorWorldPos.z - epicenterWorldPos.z) * dir.y;
            float normalized = Mathf.InverseLerp(-_halfSpanMeters, _halfSpanMeters, proj);
            return normalized * _sweepDuration;
        }
    }
}
