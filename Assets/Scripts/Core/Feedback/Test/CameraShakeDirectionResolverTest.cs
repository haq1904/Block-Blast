using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Core.Feedback.Test
{
    [TestFixture]
    public sealed class CameraShakeDirectionResolverTest
    {
        [Test]
        public void Resolve_WhenRandomDisabled_PreservesAndNormalizesConfiguredDirection()
        {
            var resolver = new CameraShakeDirectionResolver();
            Vector3 input = new Vector3(0f, -2f, 0f);

            Vector3 result = resolver.Resolve(input, useRandomDirection: false);

            Assert.AreEqual(Vector3.down, result);
        }

        [Test]
        public void Resolve_WhenConfiguredDirectionZero_FallbacksToDown()
        {
            var resolver = new CameraShakeDirectionResolver();

            Vector3 result = resolver.Resolve(Vector3.zero, useRandomDirection: false);

            Assert.AreEqual(Vector3.down, result);
        }

        [Test]
        public void Resolve_WhenRandomEnabled_ZeroAxesStayZero()
        {
            // Provider always returns 0 (sign -1)
            var resolver = new CameraShakeDirectionResolver(() => 0f);
            Vector3 input = new Vector3(0f, 1f, 0f);

            Vector3 result = resolver.Resolve(input, useRandomDirection: true);

            Assert.AreEqual(0f, result.x, 0.0001f);
            Assert.AreEqual(-1f, result.y, 0.0001f);
            Assert.AreEqual(0f, result.z, 0.0001f);
        }

        [Test]
        public void Resolve_WhenRandomEnabled_CoversAllSignCombinationsForNonZeroAxes()
        {
            // Vector (1, 1, 0) has 2 non-zero axes -> 4 combinations
            // Bits: 0 -> (-1, -1), 1 -> (-1, 1), 2 -> (1, -1), 3 -> (1, 1)
            int callIndex = 0;
            float[] sequences = new float[]
            {
                // Combination 1: (+1, +1) -> random values >= 0.5
                0.8f, 0.8f,
                // Combination 2: (-1, +1) -> 0.1, 0.8
                0.1f, 0.8f,
                // Combination 3: (+1, -1) -> 0.8, 0.1
                0.8f, 0.1f,
                // Combination 4: (-1, -1) -> 0.1, 0.1
                0.1f, 0.1f
            };

            var resolver = new CameraShakeDirectionResolver(() => sequences[callIndex++]);
            Vector3 input = new Vector3(1f, 1f, 0f);
            float expectedVal = 1f / Mathf.Sqrt(2f);

            // 1: (+, +)
            Vector3 r1 = resolver.Resolve(input, useRandomDirection: true);
            Assert.AreEqual(expectedVal, r1.x, 0.001f);
            Assert.AreEqual(expectedVal, r1.y, 0.001f);
            Assert.AreEqual(0f, r1.z, 0.001f);

            // 2: (-, +)
            Vector3 r2 = resolver.Resolve(input, useRandomDirection: true);
            Assert.AreEqual(-expectedVal, r2.x, 0.001f);
            Assert.AreEqual(expectedVal, r2.y, 0.001f);
            Assert.AreEqual(0f, r2.z, 0.001f);

            // 3: (+, -)
            Vector3 r3 = resolver.Resolve(input, useRandomDirection: true);
            Assert.AreEqual(expectedVal, r3.x, 0.001f);
            Assert.AreEqual(-expectedVal, r3.y, 0.001f);
            Assert.AreEqual(0f, r3.z, 0.001f);

            // 4: (-, -)
            Vector3 r4 = resolver.Resolve(input, useRandomDirection: true);
            Assert.AreEqual(-expectedVal, r4.x, 0.001f);
            Assert.AreEqual(-expectedVal, r4.y, 0.001f);
            Assert.AreEqual(0f, r4.z, 0.001f);
        }
    }
}
