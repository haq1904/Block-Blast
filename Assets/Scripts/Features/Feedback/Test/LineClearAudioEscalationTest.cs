using System;
using System.Collections.Generic;
using BlockBlast.Core.Feedback;
using BlockBlast.Features.Feedback.Audio;
using BlockBlast.Features.Feedback.Common;
using BlockBlast.Features.Feedback.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Test
{
    [TestFixture]
    public sealed class LineClearAudioEscalationTest
    {
        private sealed class FakeSoundFXService : ISoundFXService
        {
            public readonly List<AudioClip> PlayedClips = new List<AudioClip>();
            public readonly List<float> PlayedVolumes = new List<float>();
            public int SoundTypePlayCount { get; private set; }

            public void PlaySound(SoundFXType soundType) => SoundTypePlayCount++;
            public void PlaySound(SoundFXType soundType, float volume) => SoundTypePlayCount++;

            public void PlaySound(AudioClip clip, float volume = 1f)
            {
                PlayedClips.Add(clip);
                PlayedVolumes.Add(volume);
            }
        }

        private sealed class FakeGridService : IGridService
        {
            public int GridWidth => 8;
            public int GridHeight => 8;
            public int OccupiedCellCount => 0;
            public float OccupancyRatio => 0f;

            public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged { add { } remove { } }
            public event Action<List<CellPlacementData>> OnBlockPlaced { add { } remove { } }
            public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared { add { } remove { } }
            public event Action<List<int>, List<int>> OnPreviewLinesToClear { add { } remove { } }
            public event Action<int, int, bool> OnPlacementResolved;

            public void TriggerPlacementResolved(int tilesPlaced, int linesCleared, bool isAllClear) =>
                OnPlacementResolved?.Invoke(tilesPlaced, linesCleared, isAllClear);

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => new Vector3(gridPos.x, 0f, gridPos.y);
            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
            public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
            public bool IsCellOccupied(int col, int row) => false;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }
        }

        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; } = true;
            public HapticCapabilities Capabilities => HapticCapabilities.BasicPulse;
            public bool TryPlay(HapticFeedbackConfig config) => true;
        }

        private sealed class FakeCameraShakeService : ICameraShakeService
        {
            public bool Enabled { get; set; } = true;
            public bool IsSupported => true;
            public bool IsShaking => false;
            public bool TryPlay(in CameraShakeRequest request) => true;
            public void StopActiveShake() { }
        }

        private readonly List<UnityEngine.Object> _createdAssets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _createdAssets.Add(obj);
            return obj;
        }

        private AudioClip CreateDummyClip(string clipName)
        {
            AudioClip clip = AudioClip.Create(clipName, 64, 1, 22050, false);
            return Track(clip);
        }

        // --- Model Tests ---

        [Test]
        public void Model_ConsecutiveClears_EscalateTierByTierAndCapAtTop()
        {
            var model = new LineClearAudioEscalationModel();

            for (int expectedTier = 0; expectedTier < 8; expectedTier++)
            {
                LineClearAudioCue cue = model.RecordPlacement(1, false, graceTurns: 3, multiLineBonusPerExtraLine: 1, tierCount: 8);
                Assert.IsTrue(cue.ShouldPlay);
                Assert.AreEqual(expectedTier, cue.TierIndex);
                Assert.IsFalse(cue.IsAllClear);
            }

            // Additional consecutive clears stay clamped at top tier (index 7)
            LineClearAudioCue capped = model.RecordPlacement(1, false, graceTurns: 3, multiLineBonusPerExtraLine: 1, tierCount: 8);
            Assert.IsTrue(capped.ShouldPlay);
            Assert.AreEqual(7, capped.TierIndex);
        }

        [Test]
        public void Model_MultiLineClearOption1A_AddsBonusTiersAndCapsCleanly()
        {
            var model = new LineClearAudioEscalationModel();

            // First clear with 3 lines -> streak 0 + (3-1)*1 = tier 2
            LineClearAudioCue firstMulti = model.RecordPlacement(3, false, graceTurns: 3, multiLineBonusPerExtraLine: 1, tierCount: 8);
            Assert.IsTrue(firstMulti.ShouldPlay);
            Assert.AreEqual(2, firstMulti.TierIndex);

            // Second consecutive clear with 2 lines -> streak 1 + (2-1)*1 = tier 2
            LineClearAudioCue secondMulti = model.RecordPlacement(2, false, graceTurns: 3, multiLineBonusPerExtraLine: 1, tierCount: 8);
            Assert.AreEqual(2, secondMulti.TierIndex);

            // Third consecutive clear with 1 line -> streak 2 + 0 = tier 2
            LineClearAudioCue thirdSingle = model.RecordPlacement(1, false, graceTurns: 3, multiLineBonusPerExtraLine: 1, tierCount: 8);
            Assert.AreEqual(2, thirdSingle.TierIndex);
        }

        [Test]
        public void Model_GraceTurns_PreservesStreakWithinWindowAndResetsOnExpiry()
        {
            var model = new LineClearAudioEscalationModel();

            Assert.AreEqual(0, model.RecordPlacement(1, false, 3, 1, 8).TierIndex);

            // 2 non-clearing placements still within grace window (3 -> 2 -> 1)
            Assert.IsFalse(model.RecordPlacement(0, false, 3, 1, 8).ShouldPlay);
            Assert.IsFalse(model.RecordPlacement(0, false, 3, 1, 8).ShouldPlay);
            Assert.AreEqual(1, model.RecordPlacement(1, false, 3, 1, 8).TierIndex);

            // 3 consecutive non-clearing placements exhaust grace window -> reset to cold
            model.RecordPlacement(0, false, 3, 1, 8);
            model.RecordPlacement(0, false, 3, 1, 8);
            model.RecordPlacement(0, false, 3, 1, 8);
            Assert.AreEqual(-1, model.CurrentStreakIndex);

            // Next clear starts fresh at Tier 0
            Assert.AreEqual(0, model.RecordPlacement(1, false, 3, 1, 8).TierIndex);
        }

        // --- Pack SO Tests ---

        [Test]
        public void PackSO_ResolvesClampedTiersAllClearAndMissingClipFallback()
        {
            var pack = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            AudioClip clip0 = CreateDummyClip("Tier0");
            AudioClip clip2 = CreateDummyClip("Tier2");
            AudioClip allClearClip = CreateDummyClip("AllClear");
            pack.ConfigureForTest("TestPack", new[] { clip0, null, clip2 }, allClearClip, 0.8f);

            // Exact tier 0
            Assert.IsTrue(pack.TryResolveClip(0, false, true, out AudioClip resolved, out float vol));
            Assert.AreSame(clip0, resolved);
            Assert.AreEqual(0.8f, vol, 0.0001f);

            // Missing slot index 1 safely falls back to nearest populated lower clip (clip0)
            Assert.IsTrue(pack.TryResolveClip(1, false, true, out resolved, out _));
            Assert.AreSame(clip0, resolved);

            // Out-of-bounds index clamps to top clip (clip2)
            Assert.IsTrue(pack.TryResolveClip(99, false, true, out resolved, out _));
            Assert.AreSame(clip2, resolved);

            // All Clear returns dedicated All Clear clip when allowed
            Assert.IsTrue(pack.TryResolveClip(0, true, true, out resolved, out _));
            Assert.AreSame(allClearClip, resolved);

            // When allowAllClearClip is false, uses normal tier clip
            Assert.IsTrue(pack.TryResolveClip(2, true, false, out resolved, out _));
            Assert.AreSame(clip2, resolved);
        }

        // --- Controller Integration Tests ---

        [Test]
        public void PlayGameplayFeedbackController_PlaysEscalatingSingleShotClipsAndSuppressesDefaultGridSfx()
        {
            var clips = new AudioClip[8];
            for (int i = 0; i < 8; i++)
            {
                clips[i] = CreateDummyClip($"Note_{i + 1:00}");
            }
            AudioClip allClearClip = CreateDummyClip("Note_AllClear");

            var pack = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            pack.ConfigureForTest("TestPack", clips, allClearClip, 0.9f);

            var escalationConfig = Track(ScriptableObject.CreateInstance<LineClearAudioEscalationConfigSO>());
            escalationConfig.ConfigureForTest(pack, graceTurns: 3, multiLineBonusPerExtraLine: 1, useAllClearClip: true);

            var feedbackConfig = Track(ScriptableObject.CreateInstance<PlayGameplayFeedbackConfigSO>());
            feedbackConfig.ConfigureForTest(null, null, null, 2, null, null, escalationConfig);

            var holder = Track(new GameObject("FeedbackHolder"));
            var gridView = holder.AddComponent<GridView>();
            var controller = holder.AddComponent<PlayGameplayFeedbackController>();

            var fakeGrid = new FakeGridService();
            var fakeSfx = new FakeSoundFXService();
            var player = new FeedbackProfilePlayer(() => new FakeHapticService(), () => new FakeCameraShakeService());

            controller.InitializeForTest(feedbackConfig, player, fakeGrid, null, gridView, fakeSfx);

            // GridView default static clearSound must be suppressed to prevent double-audio
            Assert.IsTrue(gridView.SuppressDefaultLineClearSfx);

            // Clear 1 (1 line) -> Note_01
            fakeGrid.TriggerPlacementResolved(4, 1, false);
            gridView.TriggerLineClearPresentationForTest(1, Vector3.zero);

            // Clear 2 (1 line) -> Note_02
            fakeGrid.TriggerPlacementResolved(4, 1, false);
            gridView.TriggerLineClearPresentationForTest(1, Vector3.zero);

            // Clear 3 (2 lines, Option 1A bonus +1) -> streak 2 + 1 = index 3 -> Note_04
            fakeGrid.TriggerPlacementResolved(4, 2, false);
            gridView.TriggerLineClearPresentationForTest(2, Vector3.zero);

            // Clear 4 (All Clear) -> Note_AllClear
            fakeGrid.TriggerPlacementResolved(4, 1, true);
            gridView.TriggerLineClearPresentationForTest(1, Vector3.zero);

            Assert.AreEqual(4, fakeSfx.PlayedClips.Count);
            Assert.AreSame(clips[0], fakeSfx.PlayedClips[0]);
            Assert.AreSame(clips[1], fakeSfx.PlayedClips[1]);
            Assert.AreSame(clips[3], fakeSfx.PlayedClips[2]);
            Assert.AreSame(allClearClip, fakeSfx.PlayedClips[3]);
            Assert.AreEqual(0.9f, fakeSfx.PlayedVolumes[0], 0.0001f);
        }

        [Test]
        public void PlayGameplayFeedbackController_WithoutAudioConfig_KeepsDefaultGridSfxEnabled()
        {
            var feedbackConfig = Track(ScriptableObject.CreateInstance<PlayGameplayFeedbackConfigSO>());
            feedbackConfig.ConfigureForTest(null, null, null, 2, null, null, null);

            var holder = Track(new GameObject("FeedbackHolderNoAudio"));
            var gridView = holder.AddComponent<GridView>();
            var controller = holder.AddComponent<PlayGameplayFeedbackController>();

            var fakeGrid = new FakeGridService();
            var fakeSfx = new FakeSoundFXService();
            var player = new FeedbackProfilePlayer(() => new FakeHapticService(), () => new FakeCameraShakeService());

            controller.InitializeForTest(feedbackConfig, player, fakeGrid, null, gridView, fakeSfx);

            Assert.IsFalse(gridView.SuppressDefaultLineClearSfx);

            fakeGrid.TriggerPlacementResolved(4, 1, false);
            gridView.TriggerLineClearPresentationForTest(1, Vector3.zero);
            Assert.AreEqual(0, fakeSfx.PlayedClips.Count);
        }

        [Test]
        public void ConfigSO_RandomPerSession_PicksFromPoolAndAvoidsBackToBackRepeat()
        {
            var packA = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            packA.ConfigureForTest("PackA", new[] { CreateDummyClip("A1") });
            var packB = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            packB.ConfigureForTest("PackB", new[] { CreateDummyClip("B1") });

            var config = Track(ScriptableObject.CreateInstance<LineClearAudioEscalationConfigSO>());
            config.ConfigureForTest(
                activePack: packA,
                selectionMode: LineClearAudioPackSelectionMode.RandomPerSession,
                packPool: new[] { packA, packB });

            // With previousSessionPack = packA, only packB remains -> guaranteed no immediate repeat
            LineClearAudioPackSO pickedAfterA = config.SelectPackForSession(packA, _ => 0);
            Assert.AreSame(packB, pickedAfterA);

            LineClearAudioPackSO pickedAfterB = config.SelectPackForSession(packB, _ => 0);
            Assert.AreSame(packA, pickedAfterB);
        }

        [Test]
        public void PlayGameplayFeedbackController_RandomPerSession_StaysConsistentWithinSessionAndSwitchesOnNextSession()
        {
            AudioClip clipA1 = CreateDummyClip("A_01");
            AudioClip clipA2 = CreateDummyClip("A_02");
            AudioClip clipB1 = CreateDummyClip("B_01");
            AudioClip clipB2 = CreateDummyClip("B_02");

            var packA = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            packA.ConfigureForTest("PackA", new[] { clipA1, clipA2 });
            var packB = Track(ScriptableObject.CreateInstance<LineClearAudioPackSO>());
            packB.ConfigureForTest("PackB", new[] { clipB1, clipB2 });

            var escalationConfig = Track(ScriptableObject.CreateInstance<LineClearAudioEscalationConfigSO>());
            escalationConfig.ConfigureForTest(
                activePack: packA,
                graceTurns: 3,
                multiLineBonusPerExtraLine: 1,
                useAllClearClip: true,
                selectionMode: LineClearAudioPackSelectionMode.RandomPerSession,
                packPool: new[] { packA, packB });

            var feedbackConfig = Track(ScriptableObject.CreateInstance<PlayGameplayFeedbackConfigSO>());
            feedbackConfig.ConfigureForTest(null, null, null, 2, null, null, escalationConfig);

            // Session 1: multiple clears in the same game must stay on the same pack
            var holder1 = Track(new GameObject("Session1"));
            var gridView1 = holder1.AddComponent<GridView>();
            var controller1 = holder1.AddComponent<PlayGameplayFeedbackController>();
            var fakeGrid1 = new FakeGridService();
            var fakeSfx1 = new FakeSoundFXService();
            var player1 = new FeedbackProfilePlayer(() => new FakeHapticService(), () => new FakeCameraShakeService());
            controller1.InitializeForTest(feedbackConfig, player1, fakeGrid1, null, gridView1, fakeSfx1);

            LineClearAudioPackSO firstSessionPack = controller1.ActiveSessionAudioPack;
            Assert.IsNotNull(firstSessionPack);

            fakeGrid1.TriggerPlacementResolved(4, 1, false);
            gridView1.TriggerLineClearPresentationForTest(1, Vector3.zero);
            fakeGrid1.TriggerPlacementResolved(4, 1, false);
            gridView1.TriggerLineClearPresentationForTest(1, Vector3.zero);

            Assert.AreEqual(2, fakeSfx1.PlayedClips.Count);
            Assert.AreSame(firstSessionPack.EscalationClips[0], fakeSfx1.PlayedClips[0]);
            Assert.AreSame(firstSessionPack.EscalationClips[1], fakeSfx1.PlayedClips[1]);

            // Session 2 (e.g., Restart or Next Game): must pick the other pack (no immediate repeat)
            var holder2 = Track(new GameObject("Session2"));
            var gridView2 = holder2.AddComponent<GridView>();
            var controller2 = holder2.AddComponent<PlayGameplayFeedbackController>();
            var fakeGrid2 = new FakeGridService();
            var fakeSfx2 = new FakeSoundFXService();
            var player2 = new FeedbackProfilePlayer(() => new FakeHapticService(), () => new FakeCameraShakeService());
            controller2.InitializeForTest(feedbackConfig, player2, fakeGrid2, null, gridView2, fakeSfx2);

            Assert.IsNotNull(controller2.ActiveSessionAudioPack);
            Assert.AreNotSame(firstSessionPack, controller2.ActiveSessionAudioPack);
        }
    }
}
