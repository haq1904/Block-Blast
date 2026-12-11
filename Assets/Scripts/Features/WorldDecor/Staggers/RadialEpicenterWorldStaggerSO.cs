using UnityEngine;

namespace BlockBlast.Features.WorldDecor
{
    [CreateAssetMenu(fileName = "RadialEpicenterWorldStagger", menuName = "BlockBlast/World Decor/Staggers/Radial Epicenter")]
    public sealed class RadialEpicenterWorldStaggerSO : WorldStaggerSO
    {
        [Min(0f)] [SerializeField] private float _secondsPerUnit = 0.025f;
        [Min(0f)] [SerializeField] private float _maxSpreadDuration = 0.45f;

        public void Configure(float secondsPerUnit, float maxSpreadDuration)
        {
            _secondsPerUnit = Mathf.Max(0f, secondsPerUnit);
            _maxSpreadDuration = Mathf.Max(0f, maxSpreadDuration);
        }

        public override float CalculateDelay(
            Vector3 actorWorldPos,
            Vector3 epicenterWorldPos,
            int orderIndex,
            int totalSelected)
        {
            float dx = actorWorldPos.x - epicenterWorldPos.x;
            float dz = actorWorldPos.z - epicenterWorldPos.z;
            float distXZ = Mathf.Sqrt(dx * dx + dz * dz);
            return Mathf.Min(_maxSpreadDuration, distXZ * _secondsPerUnit);
        }
    }
}
