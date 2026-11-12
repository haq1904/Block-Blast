using System;
using UnityEngine;

namespace BlockBlast.Core.Feedback
{
    /// <summary>
    /// Allocation-free direction resolver supporting fixed directions and symmetric sign-randomization.
    /// </summary>
    public sealed class CameraShakeDirectionResolver : ICameraShakeDirectionResolver
    {
        private const float Epsilon = 0.0001f;

        public static CameraShakeDirectionResolver Default { get; } = new CameraShakeDirectionResolver();

        private readonly Func<float> _randomProvider;

        public CameraShakeDirectionResolver(Func<float> randomProvider = null)
        {
            _randomProvider = randomProvider ?? (() => UnityEngine.Random.value);
        }

        public Vector3 Resolve(Vector3 configuredDirection, bool useRandomDirection)
        {
            Vector3 baseDir = configuredDirection.sqrMagnitude < (Epsilon * Epsilon)
                ? Vector3.down
                : configuredDirection;

            if (!useRandomDirection)
            {
                return baseDir.normalized;
            }

            float x = ResolveAxis(baseDir.x);
            float y = ResolveAxis(baseDir.y);
            float z = ResolveAxis(baseDir.z);

            Vector3 result = new Vector3(x, y, z);
            return result.sqrMagnitude < (Epsilon * Epsilon) ? Vector3.down : result.normalized;
        }

        private float ResolveAxis(float component)
        {
            float abs = Mathf.Abs(component);
            if (abs <= Epsilon)
            {
                return 0f;
            }

            float sign = _randomProvider() < 0.5f ? -1f : 1f;
            return abs * sign;
        }
    }
}
