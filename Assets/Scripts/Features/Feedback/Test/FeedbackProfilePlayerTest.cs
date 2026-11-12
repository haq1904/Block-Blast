using System;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Common;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Test
{
    [TestFixture]
    public sealed class FeedbackProfilePlayerTest
    {
        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; } = true;
            public HapticCapabilities Capabilities => HapticCapabilities.BasicPulse | HapticCapabilities.Pattern | HapticCapabilities.Intensity;
            public int PlayCount { get; private set; }
            public HapticFeedbackConfig LastConfig { get; private set; }
            public bool ReturnValue { get; set; } = true;

            public bool TryPlay(HapticFeedbackConfig config)
            {
                if (!Enabled) return false;
                PlayCount++;
                LastConfig = config;
                return ReturnValue;
            }
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; } = true;
            public bool IsSupported => true;
            public bool IsShaking { get; set; }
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

            public void StopActiveShake()
            {
                IsShaking = false;
            }
        }

        private FakeHapticService _fakeHaptic;
        private FakeCameraShakeService _fakeCamera;
        private float _currentTime;
        private FeedbackProfilePlayer _player;
        private FeedbackProfileSO _profileBoth;
        private FeedbackProfileSO _profileHapticOnly;
        private FeedbackProfileSO _profileCameraOnly;

        [SetUp]
        public void SetUp()
        {
            _fakeHaptic = new FakeHapticService();
            _fakeCamera = new FakeCameraShakeService();
            _currentTime = 10f;

            _player = new FeedbackProfilePlayer(
                hapticResolver: () => _fakeHaptic,
                cameraResolver: () => _fakeCamera,
                timeProvider: () => _currentTime);

            _profileBoth = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileBoth.ConfigureForTest(
                haptic: new HapticFeedbackConfig(true, HapticPattern.ImpactMedium, 0.8f),
                cameraShake: new CameraShakeFeedbackConfig(true, CameraShakeImpulseShape.Bump, 0.3f, 0.12f),
                cooldownSeconds: 0.2f);

            _profileHapticOnly = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileHapticOnly.ConfigureForTest(
                haptic: new HapticFeedbackConfig(true, HapticPattern.ImpactLight, 0.4f),
                cameraShake: new CameraShakeFeedbackConfig(false, CameraShakeImpulseShape.Bump, 0f, 0f),
                cooldownSeconds: 0.1f);

            _profileCameraOnly = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileCameraOnly.ConfigureForTest(
                haptic: new HapticFeedbackConfig(false, HapticPattern.None, 0f),
                cameraShake: new CameraShakeFeedbackConfig(true, CameraShakeImpulseShape.Explosion, 0.8f, 0.25f),
                cooldownSeconds: 0.3f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_profileBoth != null) UnityEngine.Object.DestroyImmediate(_profileBoth);
            if (_profileHapticOnly != null) UnityEngine.Object.DestroyImmediate(_profileHapticOnly);
            if (_profileCameraOnly != null) UnityEngine.Object.DestroyImmediate(_profileCameraOnly);
        }

        [Test]
        public void TryPlay_WhenProfileNull_ReturnsFalse()
        {
            bool result = _player.TryPlay(null);

            Assert.IsFalse(result);
            Assert.AreEqual(0, _fakeHaptic.PlayCount);
            Assert.AreEqual(0, _fakeCamera.PlayCount);
        }

        [Test]
        public void TryPlay_WhenBothConfigured_DispatchesToBothServices()
        {
            Vector3 testPos = new Vector3(1f, 2f, 3f);

            bool result = _player.TryPlay(_profileBoth, testPos);

            Assert.IsTrue(result);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);
            Assert.AreSame(_profileBoth.Haptic, _fakeHaptic.LastConfig);

            Assert.AreEqual(1, _fakeCamera.PlayCount);
            Assert.AreSame(_profileBoth.CameraShake, _fakeCamera.LastRequest.Config);
            Assert.IsTrue(_fakeCamera.LastRequest.ExplicitPosition.HasValue);
            Assert.AreEqual(testPos, _fakeCamera.LastRequest.ExplicitPosition.Value);
        }

        [Test]
        public void TryPlay_WhenHapticOnly_OnlyDispatchesToHaptics()
        {
            bool result = _player.TryPlay(_profileHapticOnly);

            Assert.IsTrue(result);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);
            Assert.AreEqual(0, _fakeCamera.PlayCount);
        }

        [Test]
        public void TryPlay_WhenCameraOnly_OnlyDispatchesToCamera()
        {
            bool result = _player.TryPlay(_profileCameraOnly);

            Assert.IsTrue(result);
            Assert.AreEqual(0, _fakeHaptic.PlayCount);
            Assert.AreEqual(1, _fakeCamera.PlayCount);
        }

        [Test]
        public void TryPlay_WhenCoolingDown_BlocksSubsequentPlayUntilElapsed()
        {
            bool firstPlay = _player.TryPlay(_profileBoth);
            Assert.IsTrue(firstPlay);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);

            // Advance by half cooldown duration
            _currentTime += 0.1f;
            Assert.IsTrue(_player.IsProfileCoolingDown(_profileBoth));

            bool secondPlay = _player.TryPlay(_profileBoth);
            Assert.IsFalse(secondPlay);
            Assert.AreEqual(1, _fakeHaptic.PlayCount);

            // Advance past full cooldown duration
            _currentTime += 0.15f; // total delta 0.25f > 0.2f
            Assert.IsFalse(_player.IsProfileCoolingDown(_profileBoth));

            bool thirdPlay = _player.TryPlay(_profileBoth);
            Assert.IsTrue(thirdPlay);
            Assert.AreEqual(2, _fakeHaptic.PlayCount);
        }

        [Test]
        public void TryPlay_WhenServicesDisabled_ReturnsFalse()
        {
            _fakeHaptic.Enabled = false;
            _fakeCamera.Enabled = false;

            bool result = _player.TryPlay(_profileBoth);

            Assert.IsFalse(result);
            Assert.IsFalse(_player.IsProfileCoolingDown(_profileBoth));
        }

        [Test]
        public void ResetCooldowns_ClearsActiveCooldowns()
        {
            _player.TryPlay(_profileBoth);
            Assert.IsTrue(_player.IsProfileCoolingDown(_profileBoth));

            _player.ResetCooldowns();

            Assert.IsFalse(_player.IsProfileCoolingDown(_profileBoth));
            bool replay = _player.TryPlay(_profileBoth);
            Assert.IsTrue(replay);
        }
    }
}
