using BlockBlast.Features.Lobby;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class LobbyCanvasScalerAdaptiveViewTest
    {
        private GameObject _go;
        private LobbyCanvasScalerAdaptiveView _adaptive;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("TestAdaptiveCanvas");
            _go.AddComponent<Canvas>();
            _go.AddComponent<CanvasScaler>();
            _adaptive = _go.AddComponent<LobbyCanvasScalerAdaptiveView>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                Object.DestroyImmediate(_go);
            }
        }

        [TestCase(1080, 1920, 0f)]
        [TestCase(1080, 2340, 0f)]
        [TestCase(1080, 2400, 0f)]
        [TestCase(1536, 2048, 0.5f)]
        [TestCase(1200, 1800, 0.5f)]
        [TestCase(0, 0, 0f)]
        public void ComputeMatchForDimensions_SelectsPhoneOrTabletMatch(int width, int height, float expectedMatch)
        {
            float actual = _adaptive.ComputeMatchForDimensions(width, height);
            Assert.AreEqual(expectedMatch, actual, 0.001f);
        }
    }
}
