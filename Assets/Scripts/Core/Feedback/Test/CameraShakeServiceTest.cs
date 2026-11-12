using NUnit.Framework;
using UnityEngine;
using BlockBlast.Core.Feedback;

namespace BlockBlast.Core.Feedback.Test
{
    [TestFixture]
    public sealed class CameraShakeServiceTest
    {
        private sealed class FakeCameraShakeBackend : ICameraShakeBackend
        {
            public bool IsSupported { get; set; } = true;
            public int PlayCount { get; private set; }
            public int StopCount { get; private set; }
            public CameraShakeRequest LastRequest { get; private set; }
            public bool ReturnValue { get; set; } = true;

            public bool TryPlay(in CameraShakeRequest request)
            {
                PlayCount++;
                LastRequest = request;
                return ReturnValue;
            }

            public void StopActiveShake()
            {
                StopCount++;
            }

            public void Reset()
            {
                PlayCount = 0;
                StopCount = 0;
                LastRequest = default;
                ReturnValue = true;
            }
        }

        private FakeCameraShakeBackend _backend;
        private CameraShakeSystemSettingsSO _settings;
        private CameraShakeFeedbackConfig _configStandard;
        private CameraShakeFeedbackConfig _configZero;
        private CameraShakeFeedbackConfig _configDisabled;

        [SetUp]
        public void SetUp()
        {
            _backend = new FakeCameraShakeBackend();

            _settings = ScriptableObject.CreateInstance<CameraShakeSystemSettingsSO>();
            _settings.InitializeForTesting(enabledByDefault: true, globalIntensity: 1f);

            _configStandard = new CameraShakeFeedbackConfig(
                enabled: true,
                shape: CameraShakeImpulseShape.Bump,
                amplitude: 0.5f,
                duration: 0.2f);

            _configZero = new CameraShakeFeedbackConfig(
                enabled: true,
                shape: CameraShakeImpulseShape.Bump,
                amplitude: 0f,
                duration: 0.2f);

            _configDisabled = new CameraShakeFeedbackConfig(
                enabled: false,
                shape: CameraShakeImpulseShape.Bump,
                amplitude: 0.5f,
                duration: 0.2f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null) Object.DestroyImmediate(_settings);
        }

        [Test]
        public void InitialState_ReflectsSettingsAndBackendSupport()
        {
            _settings.InitializeForTesting(enabledByDefault: false, globalIntensity: 0.7f);
            var service = new CameraShakeService(_backend, _settings);

            Assert.IsFalse(service.Enabled);
            Assert.IsTrue(service.IsSupported);

            _backend.IsSupported = false;
            Assert.IsFalse(service.IsSupported);
        }

        [Test]
        public void TryPlay_WhenDisabled_ReturnsFalseAndDoesNotCallBackend()
        {
            var service = new CameraShakeService(_backend, _settings)
            {
                Enabled = false
            };

            var request = new CameraShakeRequest(_configStandard);
            bool result = service.TryPlay(in request);

            Assert.IsFalse(result);
            Assert.AreEqual(0, _backend.PlayCount);
        }

        [Test]
        public void TryPlay_WhenBackendUnsupported_ReturnsFalse()
        {
            _backend.IsSupported = false;
            var service = new CameraShakeService(_backend, _settings);

            var request = new CameraShakeRequest(_configStandard);
            bool result = service.TryPlay(in request);

            Assert.IsFalse(result);
            Assert.AreEqual(0, _backend.PlayCount);
        }

        [Test]
        public void TryPlay_WhenConfigNullOrDisabled_ReturnsFalse()
        {
            var service = new CameraShakeService(_backend, _settings);

            var requestNull = new CameraShakeRequest(null);
            var requestDisabled = new CameraShakeRequest(_configDisabled);

            Assert.IsFalse(service.TryPlay(in requestNull));
            Assert.IsFalse(service.TryPlay(in requestDisabled));
            Assert.AreEqual(0, _backend.PlayCount);
        }

        [Test]
        public void TryPlay_CalculatesEffectiveAmplitude_AndForwardsRequestCorrectly()
        {
            _settings.InitializeForTesting(enabledByDefault: true, globalIntensity: 0.8f);
            var service = new CameraShakeService(_backend, _settings);

            Vector3 explicitPos = new Vector3(10f, 20f, 30f);
            Vector3 explicitDir = new Vector3(0f, 1f, 0f);

            var request = new CameraShakeRequest(
                _configStandard,
                explicitPosition: explicitPos,
                explicitDirection: explicitDir);

            bool result = service.TryPlay(in request);

            Assert.IsTrue(result);
            Assert.AreEqual(1, _backend.PlayCount);

            // 0.5 (amplitude) * 0.8 (global) = 0.4
            Assert.AreEqual(0.4f, _backend.LastRequest.EffectiveAmplitude, 0.001f);
            Assert.AreSame(_configStandard, _backend.LastRequest.Config);
            Assert.AreEqual(explicitPos, _backend.LastRequest.ExplicitPosition);
            Assert.AreEqual(explicitDir, _backend.LastRequest.ExplicitDirection);
        }

        [Test]
        public void TryPlay_WhenEffectiveAmplitudeZero_ReturnsFalse()
        {
            var service = new CameraShakeService(_backend, _settings);

            var request = new CameraShakeRequest(_configZero);
            bool result = service.TryPlay(in request);

            Assert.IsFalse(result);
            Assert.AreEqual(0, _backend.PlayCount);
        }

        [Test]
        public void TryPlay_PropagatesBackendFailure()
        {
            _backend.ReturnValue = false;
            var service = new CameraShakeService(_backend, _settings);

            var request = new CameraShakeRequest(_configStandard);
            bool result = service.TryPlay(in request);

            Assert.IsFalse(result);
            Assert.AreEqual(1, _backend.PlayCount);
        }

        [Test]
        public void NullCameraShakeBackend_IsUnsupportedAndReturnsFalse()
        {
            var nullBackend = NullCameraShakeBackend.Instance;
            Assert.IsFalse(nullBackend.IsSupported);

            var request = new CameraShakeRequest(_configStandard);
            Assert.IsFalse(nullBackend.TryPlay(in request));
        }

        private sealed class FakeFeedbackClock : IFeedbackClock
        {
            public double CurrentTime { get; set; } = 100.0;
            public double RealtimeSinceStartup => CurrentTime;
        }

        private sealed class FakeDirectionResolver : ICameraShakeDirectionResolver
        {
            public Vector3 ResolvedResult { get; set; } = Vector3.up;
            public int CallCount { get; private set; }

            public Vector3 Resolve(Vector3 configuredDirection, bool useRandomDirection)
            {
                CallCount++;
                return ResolvedResult;
            }
        }

        [Test]
        public void TryPlay_WhenIdle_Success_SetsIsShakingAndCallsBackendOnce()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            bool result = service.TryPlay(in request);

            Assert.IsTrue(result);
            Assert.AreEqual(1, _backend.PlayCount);
            Assert.IsTrue(service.IsShaking);
        }

        [Test]
        public void TryPlay_WhileActive_RejectsSecondRequestAndDoesNotCallBackend()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            bool firstResult = service.TryPlay(in request);
            Assert.IsTrue(firstResult);
            Assert.AreEqual(1, _backend.PlayCount);

            // Advance time within duration (0.2s duration -> at 10.1s still active)
            clock.CurrentTime = 10.1;
            Assert.IsTrue(service.IsShaking);

            bool secondResult = service.TryPlay(in request);
            Assert.IsFalse(secondResult);
            Assert.AreEqual(1, _backend.PlayCount, "Backend must not receive stacked shake requests.");
        }

        [Test]
        public void TryPlay_AfterDurationExpires_AcceptsNewRequest()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            Assert.IsTrue(service.TryPlay(in request));

            // Advance time past duration (10.0 + 0.2 = 10.2 -> at 10.21 expired)
            clock.CurrentTime = 10.21;
            Assert.IsFalse(service.IsShaking);

            bool secondResult = service.TryPlay(in request);
            Assert.IsTrue(secondResult);
            Assert.AreEqual(2, _backend.PlayCount);
        }

        [Test]
        public void TryPlay_WhenBackendFails_DoesNotLockCamera()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            _backend.ReturnValue = false;
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            bool result = service.TryPlay(in request);

            Assert.IsFalse(result);
            Assert.IsFalse(service.IsShaking, "Camera must not remain locked when backend fails.");
        }

        [Test]
        public void StopActiveShake_CancelsBackendAndClearsActiveState()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            Assert.IsTrue(service.TryPlay(in request));
            Assert.IsTrue(service.IsShaking);

            service.StopActiveShake();

            Assert.IsFalse(service.IsShaking);
            Assert.AreEqual(1, _backend.StopCount);
        }

        [Test]
        public void SettingEnabledFalse_InvokesStopActiveShake()
        {
            var clock = new FakeFeedbackClock { CurrentTime = 10.0 };
            var service = new CameraShakeService(_backend, _settings, clock);

            var request = new CameraShakeRequest(_configStandard);
            Assert.IsTrue(service.TryPlay(in request));
            Assert.IsTrue(service.IsShaking);

            service.Enabled = false;

            Assert.IsFalse(service.IsShaking);
            Assert.AreEqual(1, _backend.StopCount);
        }

        [Test]
        public void TryPlay_WithExplicitDirection_BypassesDirectionResolver()
        {
            var resolver = new FakeDirectionResolver();
            var service = new CameraShakeService(_backend, _settings, directionResolver: resolver);

            Vector3 explicitDir = new Vector3(1f, 0f, 0f);
            var request = new CameraShakeRequest(_configStandard, explicitDirection: explicitDir);

            Assert.IsTrue(service.TryPlay(in request));
            Assert.AreEqual(0, resolver.CallCount);
            Assert.AreEqual(explicitDir, _backend.LastRequest.ExplicitDirection);
        }

        [Test]
        public void TryPlay_WithoutExplicitDirection_UsesDirectionResolver()
        {
            var resolver = new FakeDirectionResolver { ResolvedResult = new Vector3(0f, 1f, 0f) };
            var service = new CameraShakeService(_backend, _settings, directionResolver: resolver);

            var request = new CameraShakeRequest(_configStandard);

            Assert.IsTrue(service.TryPlay(in request));
            Assert.AreEqual(1, resolver.CallCount);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), _backend.LastRequest.ExplicitDirection);
        }
    }
}
