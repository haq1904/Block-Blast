using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization;
using BlockBlast.Features.WorldDecor;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldReactionControllerTest
    {
        private readonly List<Object> _createdObjects = new();
        private float _fakeTime;

        private WorldReactionModel _model;
        private WorldAnimationProfileSO _profile;
        private WorldDecorArchetypeSO _archetype;
        private WorldDecorArchetypeSO _overrideArchetype;
        private ScaleBounceWorldMotionSO _motionSingle;
        private HopCheerWorldMotionSO _motionTable;
        private RadialEpicenterWorldStaggerSO _radialStagger;

        private GameObject _rootObj;
        private WorldReactionView _reactionView;
        private WorldReactionController _controller;

        [SetUp]
        public void SetUp()
        {
            _fakeTime = 10f;
            _model = new WorldReactionModel();

            _motionSingle = Track(ScriptableObject.CreateInstance<ScaleBounceWorldMotionSO>());
            _motionSingle.Configure(WorldScaleBounceMode.ScaleUpThenSettle, 1.15f, 0.35f);

            _motionTable = Track(ScriptableObject.CreateInstance<HopCheerWorldMotionSO>());
            _motionTable.Configure(0.75f, 0.6f);

            _radialStagger = Track(ScriptableObject.CreateInstance<RadialEpicenterWorldStaggerSO>());
            _radialStagger.Configure(0.05f, 0.5f);

            _archetype = Track(ScriptableObject.CreateInstance<WorldDecorArchetypeSO>());
            _archetype.Configure(
                WorldDecorCategory.Critter,
                participatesInReactions: true,
                enableIdleLoop: false,
                initialDelayRange: new Vector2(0.5f, 1.5f),
                idleIntervalRange: new Vector2(3f, 5f),
                weightedIdleMotions: new[] { new WeightedIdleMotionEntry { motion = _motionSingle, weight = 1f } },
                singleLineMotion: _motionSingle,
                multiClear2Motion: _motionSingle,
                multiClear3Motion: _motionSingle,
                megaClear4PlusMotion: _motionSingle,
                tableClearMotion: _motionTable,
                gameOverMotion: _motionSingle);

            _overrideArchetype = Track(ScriptableObject.CreateInstance<WorldDecorArchetypeSO>());
            _overrideArchetype.Configure(
                WorldDecorCategory.Critter,
                participatesInReactions: true,
                enableIdleLoop: false,
                initialDelayRange: new Vector2(0.5f, 1.5f),
                idleIntervalRange: new Vector2(3f, 5f),
                weightedIdleMotions: null,
                singleLineMotion: _motionTable,
                multiClear2Motion: null,
                multiClear3Motion: null,
                megaClear4PlusMotion: null,
                tableClearMotion: null,
                gameOverMotion: null);

            var directives = new[]
            {
                new WorldTierDirective
                {
                    tier = WorldReactionTier.SingleLine,
                    baseDelay = 0.05f,
                    participationRatio = 0.5f,
                    maxParticipatingActors = 2,
                    cooldownSeconds = 0.25f,
                    intensity = 1f,
                    durationScale = 1f,
                    sfxClip = null,
                    sfxVolume = 0.6f,
                    vfxBursts = null
                },
                new WorldTierDirective
                {
                    tier = WorldReactionTier.MultiClear3,
                    baseDelay = 0.05f,
                    participationRatio = 1f,
                    maxParticipatingActors = 10,
                    cooldownSeconds = 0.25f,
                    intensity = 1.2f,
                    durationScale = 1f,
                    sfxClip = null,
                    sfxVolume = 0.6f,
                    vfxBursts = null
                },
                new WorldTierDirective
                {
                    tier = WorldReactionTier.TableClear,
                    baseDelay = 0.08f,
                    participationRatio = 1f,
                    maxParticipatingActors = 20,
                    cooldownSeconds = 0.5f,
                    intensity = 1.5f,
                    durationScale = 1f,
                    sfxClip = null,
                    sfxVolume = 0.8f,
                    vfxBursts = null
                }
            };

            _profile = Track(ScriptableObject.CreateInstance<WorldAnimationProfileSO>());
            _profile.Configure(
                "test_world",
                new Vector3(0f, -1f, 5f),
                maxReactionRadius: 30f,
                WorldTierThresholdConfig.Default,
                WorldMoodConfig.Default,
                _radialStagger,
                _radialStagger,
                directives);

            _rootObj = Track(new GameObject("WorldContentRoot_Test"));
            _reactionView = _rootObj.AddComponent<WorldReactionView>();
            _controller = _rootObj.AddComponent<WorldReactionController>();
            _controller.ConfigureForTest(_profile, _reactionView, () => _fakeTime);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _createdObjects.Add(obj);
            return obj;
        }

        private WorldDecorActorView SpawnActor(string name, Vector3 position, WorldDecorArchetypeSO archetype)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_rootObj.transform);
            go.transform.position = position;
            var actor = go.AddComponent<WorldDecorActorView>();
            actor.Configure(archetype);
            _reactionView.RegisterActor(actor);
            return actor;
        }

        [Test]
        public void Model_EvaluateLineClearTier_MapsCountsAccurately()
        {
            var thresholds = WorldTierThresholdConfig.Default;

            Assert.AreEqual(WorldReactionTier.None, _model.EvaluateLineClearTier(0, in thresholds));
            Assert.AreEqual(WorldReactionTier.SingleLine, _model.EvaluateLineClearTier(1, in thresholds));
            Assert.AreEqual(WorldReactionTier.MultiClear2, _model.EvaluateLineClearTier(2, in thresholds));
            Assert.AreEqual(WorldReactionTier.MultiClear3, _model.EvaluateLineClearTier(3, in thresholds));
            Assert.AreEqual(WorldReactionTier.MegaClear4Plus, _model.EvaluateLineClearTier(4, in thresholds));
            Assert.AreEqual(WorldReactionTier.MegaClear4Plus, _model.EvaluateLineClearTier(6, in thresholds));
        }

        [Test]
        public void Model_TryAcquireReactionWindow_SameFrameHigherTierPreempts_SameOrLowerBlocked()
        {
            Assert.IsTrue(_model.TryAcquireReactionWindow(WorldReactionTier.MultiClear2, 10f, 0.25f, out bool p1));
            Assert.IsFalse(p1);

            // Same or lower tier within cooldown is suppressed
            Assert.IsFalse(_model.TryAcquireReactionWindow(WorldReactionTier.SingleLine, 10.05f, 0.25f, out bool p2));
            Assert.IsFalse(p2);
            Assert.IsFalse(_model.TryAcquireReactionWindow(WorldReactionTier.MultiClear2, 10.10f, 0.25f, out _));

            // Higher tier in the same frame preempts cleanly
            Assert.IsTrue(_model.TryAcquireReactionWindow(WorldReactionTier.TableClear, 10f, 0.5f, out bool p3));
            Assert.IsTrue(p3);
            Assert.AreEqual(WorldReactionTier.TableClear, _model.ActiveTier);
        }

        [Test]
        public void Controller_SameFrameLineClearThenTableClear_DispatchesTableClearAsPreemption()
        {
            SpawnActor("Critter_Near", new Vector3(1f, 0f, 5f), _archetype);

            var dispatched = new List<WorldReactionWavePayload>();
            _controller.OnReactionWaveDispatched += payload => dispatched.Add(payload);

            _controller.PlayLineClear(new WorldLineClearContext(1));
            _controller.PlayTableClear(new WorldTableClearContext(64, 1));

            Assert.AreEqual(2, dispatched.Count);
            Assert.AreEqual(WorldReactionTier.SingleLine, dispatched[0].Tier);
            Assert.IsFalse(dispatched[0].IsPreemption);
            Assert.AreEqual(WorldReactionTier.TableClear, dispatched[1].Tier);
            Assert.IsTrue(dispatched[1].IsPreemption);
            Assert.AreSame(_motionTable, dispatched[1].Commands[0].Motion);
        }

        [Test]
        public void Controller_SelectsClosestActorsFirst_AndRespectsMaxParticipatingBudget()
        {
            var far = SpawnActor("Actor_Far", new Vector3(12f, 0f, 5f), _archetype);
            var near = SpawnActor("Actor_Near", new Vector3(1f, 0f, 5f), _archetype);
            var mid = SpawnActor("Actor_Mid", new Vector3(5f, 0f, 5f), _archetype);

            WorldReactionWavePayload captured = default;
            _controller.OnReactionWaveDispatched += p => captured = p;

            // SingleLine directive allows maxParticipatingActors = 2
            _controller.PlayLineClear(new WorldLineClearContext(1, null, null, new[] { new Vector3(0f, 0f, 5f) }));

            Assert.AreEqual(2, captured.CommandCount);
            Assert.AreSame(near, captured.Commands[0].Actor);
            Assert.AreSame(mid, captured.Commands[1].Actor);
            Assert.AreNotSame(far, captured.Commands[0].Actor);
            Assert.LessOrEqual(captured.Commands[0].DelaySeconds, captured.Commands[1].DelaySeconds);
        }

        [Test]
        public void Profile_ResolveArchetype_AppliesPerWorldOverrideSafely()
        {
            var profile = Track(ScriptableObject.CreateInstance<WorldAnimationProfileSO>());
            profile.Configure(
                "candy_grove",
                Vector3.zero,
                20f,
                WorldTierThresholdConfig.Default,
                WorldMoodConfig.Default,
                _radialStagger,
                _radialStagger,
                null,
                new[]
                {
                    new WorldArchetypeOverrideEntry
                    {
                        sourceArchetype = _archetype,
                        overrideArchetype = _overrideArchetype
                    }
                });

            Assert.AreSame(_overrideArchetype, profile.ResolveArchetype(_archetype));
            Assert.AreSame(_motionTable, _overrideArchetype.ResolveReactionMotion(WorldReactionTier.SingleLine));
            Assert.AreSame(_motionTable, _overrideArchetype.ResolveReactionMotion(WorldReactionTier.TableClear));
        }

        [Test]
        public void Model_MoodMultipliers_RespondToComboAndStress()
        {
            WorldMoodSnapshot baseMood = _model.GetMoodSnapshot(in _profile.MoodConfig);
            Assert.AreEqual(1f, baseMood.IdleIntervalMultiplier, 0.001f);
            Assert.AreEqual(1f, baseMood.IdleAmplitudeMultiplier, 0.001f);

            WorldMoodSnapshot comboMood = _model.SetCombo(5, in _profile.MoodConfig);
            Assert.Less(comboMood.IdleIntervalMultiplier, 1f);
            Assert.Greater(comboMood.IdleAmplitudeMultiplier, 1f);

            WorldMoodSnapshot stressMood = _model.SetStress(true, 0.9f, in _profile.MoodConfig);
            Assert.Greater(stressMood.IdleIntervalMultiplier, comboMood.IdleIntervalMultiplier);
            Assert.Less(stressMood.IdleAmplitudeMultiplier, comboMood.IdleAmplitudeMultiplier);
        }

        [Test]
        public void Controller_ResetPresentation_RestoresModelAndEmitsResetEvent()
        {
            bool resetEmitted = false;
            _controller.OnPresentationReset += () => resetEmitted = true;
            _controller.PlayComboChanged(new WorldComboContext(4));
            _controller.PlayStressStateChanged(new WorldStressContext(true, 0.85f));
            _controller.PlayLineClear(new WorldLineClearContext(3));

            _controller.ResetPresentation();

            Assert.IsTrue(resetEmitted);
            Assert.AreEqual(0, _model.CurrentCombo);
            Assert.IsFalse(_model.IsInStress);
            Assert.AreEqual(WorldReactionTier.None, _model.ActiveTier);
        }

        [Test]
        public void WorldDecorMotion_WhenPoolServiceDestroyedBeforeCallback_DoesNotThrowMissingReference()
        {
            ServiceLocator.ClearAll();

            var poolGo = new GameObject("TempPool_Test");
            IPoolService destroyedPool = poolGo.AddComponent<ObjectPoolingManager>();
            Object.DestroyImmediate(poolGo);

            Assert.IsFalse(WorldDecorMotionSO.IsLivePoolService(destroyedPool));
            Assert.IsNull(WorldDecorMotionSO.ResolveLivePoolService(destroyedPool));

            var vfxPrefab = Track(new GameObject("FakeBurstVfx"));
            var actorGo = Track(new GameObject("DecorTarget"));
            var rig = new WorldDecorRig(actorGo.transform, Vector3.zero, Quaternion.identity, Vector3.one);

            var motionCtx = new WorldMotionContext(WorldReactionTier.None, 1f, 1f, 0, false, Vector3.zero, 0, 1, 0);
            _motionSingle.localBurstVfxPrefab = vfxPrefab;
            try
            {
                _motionSingle.Play(in rig, in motionCtx, destroyedPool);
                Assert.DoesNotThrow(() => DOTween.Complete(actorGo.transform, true));
            }
            finally
            {
                DOTween.Kill(actorGo.transform, false);
                _motionSingle.localBurstVfxPrefab = null;
                ServiceLocator.ClearAll();
            }
        }
    }
}
