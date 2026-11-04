using System;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Common;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Test
{
    [TestFixture]
    public sealed class FeedbackCuePlayerTest
    {
        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; } = true;
            public HapticCapabilities Capabilities => HapticCapabilities.BasicPulse | HapticCapabilities.Pattern | HapticCapabilities.Intensity;
            public int PlayCount { get; private set; }
            public HapticProfileSO LastProfile { get; private set; }
            public float LastScale { get; private set; }
            public bool ReturnValue { get; set; } = true;

            public bool TryPlay(HapticProfileSO profile, float runtimeIntensityScale = 1f)
            {
                if (!Enabled) return false;
                PlayCount++;
                LastProfile = profile;
                LastScale = runtimeIntensityScale;
                return ReturnValue;
            }
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; } = true;
            public bool IsSupported => true;
            public int PlayCount { get; private set; }
            public CameraShakeRequest LastRequest { get; private set; }
            public bool ReturnValue { get; set; } = true;

            public bool TryPlay(in CameraShakeRequest request)
            {
                if (!Enabled) return false;
                PlayCount++;
                LastRequest = request;
                return ReturnValue;
            }
        }

        private sealed class TestShakeProfile : CameraShakeProfileSO { }

        private FakeHapticService _fakeHaptic;
        private FakeCameraShakeService _fakeCamera;
        private float _currentTime;
        private FeedbackCuePlayer _player;
        private FeedbackCueSO _cue;
        private HapticProfileSO _hapticProfile;
        private TestShakeProfile _cameraProfile;

        [SetUp]
        public void SetUp()
        {
            _fakeHaptic = new FakeHapticService();
            _fakeCamera = new FakeCameraShakeService();
            _currentTime = 10f;

            _player = new FeedbackCuePlayer(
                hapticResolver: () => _fakeHaptic,
                cameraResolver: () => _fakeCamera,
                timeProvider: () => _currentTime);

            _hapticProfile = ScriptableObject.CreateInstance<HapticProfileSO>();
            _cameraProfile = ScriptableObject.CreateInstance<TestShakeProfile>();

            _cue = ScriptableObject.CreateInstance<FeedbackCueSO>();
            _cue.ConfigureForTest(
                hapticProfile: _hapticProfile,
                hapticScale: 0.8f,
                cameraProfile: _cameraProfile,
                cameraScale: 0.6f,
                cooldown: 0.2f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_cue != null) UnityEngine.Object.DestroyImmediate(_cue);
            if (_hapticProfile != null) UnityEngine.Object.DestroyImmediate(_hapticProfile);
            if (_cameraProfile != null) UnityEngine.Object.DestroyImmediate(_cameraProfile);
        }

        [Test]
        public void TryPlay_WhenCueNull_ReturnsFalse()
        {
            bool result = _player.TryPlay(null);

            Assert.IsFalse(result);
            Assert.AreEqual(0, _fakeHaptic.PlayCount);
            Assert.AreEqual(0, _fakeCamera.PlayCount);
        }

        [Test]
        public void TryPlay_WhenCueValid_DispatchesToBothServices()
        {
            Vector3 testPos = new Vector3(1f, 2f, 3f);

            bool result = _player.TryPlay(_cue, testPos);

            Assert.IsTrue(result);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);
            Assert.AreEqual(_hapticProfile, _fakeHaptic.LastProfile);
            Assert.AreEqual(0.8f, _fakeHaptic.LastScale, 0.001f);

            Assert.AreEqual(1, _fakeCamera.PlayCount);
            Assert.AreEqual(_cameraProfile, _fakeCamera.LastRequest.Profile);
            Assert.AreEqual(0.6f, _fakeCamera.LastRequest.RuntimeIntensityScale, 0.001f);
            Assert.IsTrue(_fakeCamera.LastRequest.ExplicitPosition.HasValue);
            Assert.AreEqual(testPos, _fakeCamera.LastRequest.ExplicitPosition.Value);
        }

        [Test]
        public void TryPlay_WhenCueCoolingDown_BlocksSubsequentPlayUntilElapsed()
        {
            bool firstPlay = _player.TryPlay(_cue);
            Assert.IsTrue(firstPlay);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);

            // Advance by half cooldown duration
            _currentTime += 0.1f;
            Assert.IsTrue(_player.IsCueCoolingDown(_cue));

            bool secondPlay = _player.TryPlay(_cue);
            Assert.IsFalse(secondPlay);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);

            // Advance past full cooldown duration
            _currentTime += 0.15f; // total delta 0.25f > 0.2f
            Assert.IsFalse(_player.IsCueCoolingDown(_cue));

            bool thirdPlay = _player.TryPlay(_cue);
            Assert.IsTrue(thirdPlay);
            Assert.AreEqual(2, _fakeHaptic.PlayCount);
        }

        [Test]
        public void TryPlay_WhenServicesDisabled_ReturnsFalse()
        {
            _fakeHaptic.Enabled = false;
            _fakeCamera.Enabled = false;

            bool result = _player.TryPlay(_cue);

            Assert.IsFalse(result);
            Assert.IsFalse(_player.IsCueCoolingDown(_cue));
        }

        [Test]
        public void ResetCooldowns_ClearsActiveCooldowns()
        {
            _player.TryPlay(_cue);
            Assert.IsTrue(_player.IsCueCoolingDown(_cue));

            _player.ResetCooldowns();

            Assert.IsFalse(_player.IsCueCoolingDown(_cue));
            bool replay = _player.TryPlay(_cue);
            Assert.IsTrue(replay);
        }
    }
}
