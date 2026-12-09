using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Common;
using BlockBlast.Features.Feedback.DebugTools;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Test
{
    [TestFixture]
    public sealed class FeedbackQuickTestControllerTest
    {
        private FeedbackQuickTestCatalogSO _catalog;
        private FeedbackProfileSO _profileA;
        private FeedbackProfileSO _profileB;
        private FakeHapticService _haptic;
        private FakeCameraShakeService _shake;
        private float _fakeTime;
        private FeedbackQuickTestSession _session;

        [SetUp]
        public void SetUp()
        {
            _fakeTime = 10f;
            _haptic = new FakeHapticService { Enabled = true, Capabilities = HapticCapabilities.Intensity };
            _shake = new FakeCameraShakeService { Enabled = true, IsSupported = true };

            _profileA = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileA.name = "Feedback_BlockPlaced";
            _profileA.ConfigureForTest(
                new HapticFeedbackConfig(true, HapticPattern.ImpactLight, 0.5f),
                new CameraShakeFeedbackConfig(true, CameraShakeImpulseShape.Bump, 0.2f, 0.1f, Vector3.down),
                cooldownSeconds: 2.0f);

            _profileB = ScriptableObject.CreateInstance<FeedbackProfileSO>();
            _profileB.name = "Feedback_AllClear";
            _profileB.ConfigureForTest(
                new HapticFeedbackConfig(true, HapticPattern.Success, 1.0f),
                new CameraShakeFeedbackConfig(true, CameraShakeImpulseShape.Explosion, 0.9f, 0.25f, Vector3.down),
                cooldownSeconds: 2.0f);

            _catalog = ScriptableObject.CreateInstance<FeedbackQuickTestCatalogSO>();
            _catalog.ConfigureForTest(
                new List<FeedbackQuickTestEntry>
                {
                    new FeedbackQuickTestEntry("Block Placed", _profileA),
                    new FeedbackQuickTestEntry("All Clear", _profileB)
                },
                centerPosition: new Vector3(0f, 0f, 5f),
                leftPosition: new Vector3(-3.5f, 0f, 5f),
                rightPosition: new Vector3(3.5f, 0f, 5f));

            var player = new FeedbackProfilePlayer(() => _haptic, () => _shake, () => _fakeTime);
            _session = new FeedbackQuickTestSession(_catalog, player, () => _haptic, () => _shake);
        }

        [TearDown]
        public void TearDown()
        {
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_profileA != null) Object.DestroyImmediate(_profileA);
            if (_profileB != null) Object.DestroyImmediate(_profileB);
        }

        [Test]
        public void SelectProfile_WithTapToPlayEnabled_TriggersImmediately()
        {
            _session.SetTapToPlay(true);
            _session.SetPositionPreset(FeedbackQuickTestPositionPreset.Left);

            bool played = _session.SelectProfile(1);

            Assert.IsTrue(played);
            Assert.AreEqual(1, _session.SelectedIndex);
            Assert.AreEqual(1, _haptic.PlayCount);
            Assert.AreEqual(1, _shake.PlayCount);
            Assert.AreEqual(new Vector3(-3.5f, 0f, 5f), _shake.LastRequest.ExplicitPosition);
            StringAssert.Contains("Played All Clear (Left)", _session.LastActionSummary);
        }

        [Test]
        public void SelectProfile_WithTapToPlayDisabled_OnlySelectsUntilTriggerCalled()
        {
            _session.SetTapToPlay(false);
            _session.SetPositionPreset(FeedbackQuickTestPositionPreset.Right);

            bool selected = _session.SelectProfile(1);

            Assert.IsTrue(selected);
            Assert.AreEqual(0, _haptic.PlayCount);
            Assert.AreEqual(0, _shake.PlayCount);

            bool triggered = _session.TriggerSelected();

            Assert.IsTrue(triggered);
            Assert.AreEqual(1, _haptic.PlayCount);
            Assert.AreEqual(1, _shake.PlayCount);
            Assert.AreEqual(new Vector3(3.5f, 0f, 5f), _shake.LastRequest.ExplicitPosition);
        }

        [Test]
        public void IgnoreCooldown_AllowsRapidRetrigger_WhenEnabled_AndRespectsCooldownWhenDisabled()
        {
            _session.SetTapToPlay(true);
            _session.SetIgnoreCooldown(false);

            Assert.IsTrue(_session.SelectProfile(0));
            Assert.IsFalse(_session.TriggerSelected(), "Second trigger inside cooldown must be blocked when IgnoreCooldown is false");
            StringAssert.Contains("Cooling down", _session.LastActionSummary);

            _session.SetIgnoreCooldown(true);
            Assert.IsTrue(_session.TriggerSelected(), "IgnoreCooldown must allow immediate retrigger");
            Assert.AreEqual(2, _haptic.PlayCount);
        }

        [Test]
        public void GetStatus_ReportsDisabledServicesClearly()
        {
            _haptic.Enabled = false;
            _shake.Enabled = false;

            bool played = _session.TriggerSelected();
            var status = _session.GetStatus();

            Assert.IsFalse(played);
            Assert.IsFalse(status.HapticEnabled);
            Assert.IsFalse(status.ShakeEnabled);
            StringAssert.Contains("Shake & Haptic OFF", status.LastActionSummary);
        }

        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; }
            public HapticCapabilities Capabilities { get; set; }
            public int PlayCount { get; private set; }

            public bool TryPlay(HapticFeedbackConfig config)
            {
                if (!Enabled || Capabilities == HapticCapabilities.None) return false;
                PlayCount++;
                return true;
            }
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; }
            public bool IsSupported { get; set; }
            public bool IsShaking => false;
            public int PlayCount { get; private set; }
            public CameraShakeRequest LastRequest { get; private set; }

            public bool TryPlay(in CameraShakeRequest request)
            {
                if (!Enabled || !IsSupported) return false;
                LastRequest = request;
                PlayCount++;
                return true;
            }

            public void StopActiveShake() { }
        }
    }
}
