using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.ScoreSystem;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldManagerTest
    {
        private GameObject _managerGo;
        private WorldManager _manager;
        private WorldCatalogSO _catalog;
        private FakeSelectionStore _selectionStore;
        private FakeSceneLoader _sceneLoader;
        private Sprite _dummySprite;
        private FakeWorldFogService _fakeFog;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();

            var texture = new Texture2D(2, 2);
            _dummySprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);

            _catalog = ScriptableObject.CreateInstance<WorldCatalogSO>();
            var defaultDef = new WorldDefinition("default", "Default World", _dummySprite, "Assets/Scenes/WorldContent/World_Default.unity", 1);
            _catalog.InitializeForTest("default", new List<WorldDefinition> { defaultDef });

            _selectionStore = new FakeSelectionStore();
            _sceneLoader = new FakeSceneLoader();
            _fakeFog = new FakeWorldFogService();
            ServiceLocator.Register<BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService>(_fakeFog);

            _managerGo = new GameObject("WorldManager");
            _manager = _managerGo.AddComponent<WorldManager>();
            _manager.Initialize(_catalog, _selectionStore, _sceneLoader);
        }

        [TearDown]
        public void TearDown()
        {
            if (_managerGo != null) UnityEngine.Object.DestroyImmediate(_managerGo);
            if (_catalog != null) UnityEngine.Object.DestroyImmediate(_catalog);
            if (_dummySprite != null)
            {
                if (_dummySprite.texture != null) UnityEngine.Object.DestroyImmediate(_dummySprite.texture);
                UnityEngine.Object.DestroyImmediate(_dummySprite);
            }
            _sceneLoader?.Dispose();
            ServiceLocator.ClearAll();
        }

        [Test]
        public void Initialize_UnknownSavedId_FallsBackToDefault()
        {
            _selectionStore.SavedId = "non_existent_world";
            _manager.Initialize(_catalog, _selectionStore, _sceneLoader);

            Assert.AreEqual("default", _manager.SelectedWorldId);
            Assert.IsFalse(_manager.HasPersistedSelection);
        }

        [Test]
        public void Initialize_KnownSavedId_RestoresSavedWorldAndMarksHasPersistedSelection()
        {
            var altDef = new WorldDefinition("cloud_garden", "Cloud Garden", _dummySprite, "Assets/Scenes/WorldContent/World_CloudGarden.unity", 1);
            _catalog.InitializeForTest("default", new List<WorldDefinition> { _catalog.Worlds[0], altDef });
            _selectionStore.SavedId = "cloud_garden";

            _manager.Initialize(_catalog, _selectionStore, _sceneLoader);

            Assert.AreEqual("cloud_garden", _manager.SelectedWorldId);
            Assert.IsTrue(_manager.HasPersistedSelection);
        }

        [Test]
        public void DesiredPresentation_DefaultsToNone()
        {
            Assert.AreEqual(WorldContentPresentation.None, _manager.DesiredPresentation);
        }

        [Test]
        public async Task ChangeWorldAsync_SuccessfulSwap_PersistsAndRaisesEvent()
        {
            var altDef = new WorldDefinition("world_forest", "Forest", _dummySprite, "Assets/Scenes/WorldContent/World_Forest.unity", 1);
            _catalog.InitializeForTest("default", new List<WorldDefinition> { _catalog.Worlds[0], altDef });

            var contentRoot = _sceneLoader.CreateFakeContentRoot("world_forest");
            _sceneLoader.NextLoadedSceneRoot = contentRoot;

            bool eventFired = false;
            _manager.SelectedWorldChanged += def =>
            {
                if (def.Id == "world_forest") eventFired = true;
            };

            var result = await _manager.ChangeWorldAsync("world_forest");

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual("world_forest", _manager.SelectedWorldId);
            Assert.AreEqual("world_forest", _selectionStore.SavedId);
            Assert.IsTrue(eventFired);
            Assert.AreEqual("Assets/Scenes/WorldContent/World_Forest.unity", _sceneLoader.LastLoadedPath);
        }

        [Test]
        public async Task ChangeWorldAsync_LoaderFails_LeavesCurrentWorldAndSelectionUnchanged()
        {
            var altDef = new WorldDefinition("world_forest", "Forest", _dummySprite, "Assets/Scenes/WorldContent/World_Forest.unity", 1);
            _catalog.InitializeForTest("default", new List<WorldDefinition> { _catalog.Worlds[0], altDef });

            _sceneLoader.FailOnLoad = true;

            var result = await _manager.ChangeWorldAsync("world_forest");

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual("default", _manager.SelectedWorldId);
            Assert.IsNull(_selectionStore.SavedId);
        }

        [Test]
        public void GameplayForwarding_GameOver_GuardedOncePerSpawnRun()
        {
            var fakeContent = new FakeContentScene("default");
            var visualManager = new FakeVisualManager();
            fakeContent.VisualManager = visualManager;
            _manager.SetActiveContentForTest(fakeContent);

            var fakeSpawn = new FakeSpawn();
            _manager.BindSpawnService(fakeSpawn);

            fakeSpawn.TriggerGameOver();
            Assert.AreEqual(1, visualManager.GameOverCallCount);

            // Second trigger guarded
            fakeSpawn.TriggerGameOver();
            Assert.AreEqual(1, visualManager.GameOverCallCount);

            // Batch spawned resets guard
            fakeSpawn.TriggerBatchSpawned();
            fakeSpawn.TriggerGameOver();
            Assert.AreEqual(2, visualManager.GameOverCallCount);
        }

        [Test]
        public void GameplayForwarding_TableClear_OnlyWhenAllClearIsTrue()
        {
            var fakeContent = new FakeContentScene("default");
            var visualManager = new FakeVisualManager();
            fakeContent.VisualManager = visualManager;
            _manager.SetActiveContentForTest(fakeContent);

            var fakeGrid = new FakeGrid();
            _manager.BindGridService(fakeGrid);

            fakeGrid.TriggerPlacementResolved(3, 1, false);
            Assert.AreEqual(0, visualManager.TableClearCallCount);

            fakeGrid.TriggerPlacementResolved(4, 2, true);
            Assert.AreEqual(1, visualManager.TableClearCallCount);
        }

        [Test]
        public void ActiveContent_WithDestroyedContentRoot_DoesNotThrow_AndClearsActiveContent()
        {
            var contentRoot = _sceneLoader.CreateFakeContentRoot("default");
            _manager.SetActiveContentForTest(contentRoot);

            UnityEngine.Object.DestroyImmediate(contentRoot.gameObject);

            Assert.IsNull(_manager.ActiveContent);
        }

        [Test]
        public void ScoreSignalBinding_InitialBind_PushesCurrentScoreSnapshotOnce()
        {
            var fakeContent = new FakeContentScene("default");
            var fakeVisual = new FakeVisualManager();
            fakeContent.VisualManager = fakeVisual;
            _manager.SetActiveContentForTest(fakeContent);

            var fakeScore = new FakeScoreService { CurrentScore = 125, RunStartHighScore = 850 };
            _manager.BindScoreService(fakeScore);

            Assert.AreEqual(1, fakeVisual.ImmediateSetCount);
            Assert.AreEqual(125, fakeVisual.LastImmediateScore);
            Assert.AreEqual(850, fakeVisual.LastRunStartHighScore);
            Assert.AreEqual(1, fakeVisual.RunStartSnapshotCount);
            Assert.AreEqual(0, fakeVisual.PlayScoreCount);
        }

        [Test]
        public void ScoreSignalBinding_ScoreEvent_UpdatesActiveWorldOnce()
        {
            var fakeContent = new FakeContentScene("default");
            var fakeVisual = new FakeVisualManager();
            fakeContent.VisualManager = fakeVisual;
            _manager.SetActiveContentForTest(fakeContent);

            var fakeScore = new FakeScoreService { CurrentScore = 0 };
            _manager.BindScoreService(fakeScore);

            fakeScore.TriggerScoreChanged(50, 50);

            Assert.AreEqual(1, fakeVisual.PlayScoreCount);
            Assert.AreEqual(50, fakeVisual.LastPlayScore);
            Assert.AreEqual(50, fakeVisual.LastGainedPoints);
        }

        [Test]
        public void ScoreSignalBinding_RebindNewService_UnsubscribesOldService()
        {
            var fakeContent = new FakeContentScene("default");
            var fakeVisual = new FakeVisualManager();
            fakeContent.VisualManager = fakeVisual;
            _manager.SetActiveContentForTest(fakeContent);

            var oldScore = new FakeScoreService { CurrentScore = 10 };
            _manager.BindScoreService(oldScore);
            Assert.AreEqual(10, fakeVisual.LastImmediateScore);

            var newScore = new FakeScoreService { CurrentScore = 500 };
            _manager.BindScoreService(newScore);
            Assert.AreEqual(500, fakeVisual.LastImmediateScore);

            oldScore.TriggerScoreChanged(999, 100);
            Assert.AreEqual(0, fakeVisual.PlayScoreCount, "Events from old score service must not affect presentation.");

            newScore.TriggerScoreChanged(550, 50);
            Assert.AreEqual(1, fakeVisual.PlayScoreCount);
            Assert.AreEqual(550, fakeVisual.LastPlayScore);
        }

        [Test]
        public void ScoreSignalBinding_BindSameOwner_IsIdempotent()
        {
            var fakeContent = new FakeContentScene("default");
            var fakeVisual = new FakeVisualManager();
            fakeContent.VisualManager = fakeVisual;
            _manager.SetActiveContentForTest(fakeContent);

            var fakeScore = new FakeScoreService { CurrentScore = 75 };
            _manager.BindScoreService(fakeScore);
            int initialCount = fakeVisual.ImmediateSetCount;

            _manager.BindScoreService(fakeScore);
            Assert.AreEqual(initialCount, fakeVisual.ImmediateSetCount, "Rebinding the exact same owner instance must be idempotent.");
        }

        [Test]
        public void ScoreSignalBinding_WorldSwapDuringPlay_ReceivesCurrentSnapshotWithoutScoreReset()
        {
            var initialContent = new FakeContentScene("default");
            var initialVisual = new FakeVisualManager();
            initialContent.VisualManager = initialVisual;
            _manager.SetActiveContentForTest(initialContent);

            var fakeScore = new FakeScoreService { CurrentScore = 350 };
            _manager.BindScoreService(fakeScore);
            Assert.AreEqual(350, initialVisual.LastImmediateScore);

            var swapContent = new FakeContentScene("world_forest");
            var swapVisual = new FakeVisualManager();
            swapContent.VisualManager = swapVisual;
            _manager.SetActiveContentForTest(swapContent);
            _manager.SynchronizeActiveWorldVisuals();

            Assert.AreEqual(350, swapVisual.LastImmediateScore);
            Assert.AreEqual(350, fakeScore.CurrentScore, "Domain score must not be reset during visual world swap.");
        }

        [Test]
        public void ScoreSignalBinding_Unbind_IsIdempotent_AndSafeWhenDestroyed()
        {
            var fakeScore = new FakeScoreService { CurrentScore = 100 };
            _manager.BindScoreService(fakeScore);

            Assert.DoesNotThrow(() =>
            {
                _manager.UnbindGameplayServices();
                _manager.UnbindGameplayServices();
            });

            Assert.DoesNotThrow(() =>
            {
                UnityEngine.Object.DestroyImmediate(_managerGo);
                _managerGo = null;
            });
        }

        [Test]
        public void HandleSceneUnloaded_MatchingScene_ClearsActiveContent()
        {
            var testScene = EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity", OpenSceneMode.Additive);
            try
            {
                var contentRoot = _sceneLoader.CreateFakeContentRoot("default");
                _manager.SetActiveContentForTest(contentRoot, testScene);

                _manager.HandleSceneUnloadedForTest(testScene);

                Assert.IsNull(_manager.ActiveContent);
            }
            finally
            {
                if (testScene.IsValid() && testScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(testScene, true);
                }
            }
        }

        [Test]
        public void HandleSceneUnloaded_NonMatchingScene_RetainsActiveContent()
        {
            var activeScene = EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity", OpenSceneMode.Additive);
            var otherScene = EditorSceneManager.OpenScene("Assets/Scenes/IntroScene.unity", OpenSceneMode.Additive);
            try
            {
                var contentRoot = _sceneLoader.CreateFakeContentRoot("default");
                _manager.SetActiveContentForTest(contentRoot, activeScene);

                _manager.HandleSceneUnloadedForTest(otherScene);

                Assert.IsNotNull(_manager.ActiveContent);
                Assert.AreSame(contentRoot, _manager.ActiveContent);
            }
            finally
            {
                if (activeScene.IsValid() && activeScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(activeScene, true);
                }
                if (otherScene.IsValid() && otherScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(otherScene, true);
                }
            }
        }

        [Test]
        public void SwapIsolation_UnloadingOldScene_DoesNotClearPromotedCandidate()
        {
            var oldScene = EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity", OpenSceneMode.Additive);
            var newScene = EditorSceneManager.OpenScene("Assets/Scenes/IntroScene.unity", OpenSceneMode.Additive);
            try
            {
                var oldRoot = _sceneLoader.CreateFakeContentRoot("default");
                _manager.SetActiveContentForTest(oldRoot, oldScene);

                var candidateRoot = _sceneLoader.CreateFakeContentRoot("world_forest");
                _manager.SetActiveContentForTest(candidateRoot, newScene);

                _manager.HandleSceneUnloadedForTest(oldScene);

                Assert.IsNotNull(_manager.ActiveContent);
                Assert.AreSame(candidateRoot, _manager.ActiveContent);
            }
            finally
            {
                if (oldScene.IsValid() && oldScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(oldScene, true);
                }
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(newScene, true);
                }
            }
        }

        [Test]
        public void TryGetLiveActiveContent_WhenTrackedSceneBecomesUnloaded_ClearsState()
        {
            var testScene = EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity", OpenSceneMode.Additive);

            var contentRoot = _sceneLoader.CreateFakeContentRoot("default");
            _manager.SetActiveContentForTest(contentRoot, testScene);

            EditorSceneManager.CloseScene(testScene, true);

            Assert.IsNull(_manager.ActiveContent);
        }

        [Test]
        public async Task EnsureSelectedContentReadyAsync_WorldAndLobby_AppliesLobbyPresentation()
        {
            await _manager.EnsureSelectedContentReadyAsync(WorldContentPresentation.WorldAndLobby);

            Assert.AreEqual(1, _sceneLoader.LoadCount);
            Assert.IsNotNull(_manager.ActiveContent);
            Assert.AreEqual("default", _manager.ActiveContent.WorldId);
            var root = _manager.ActiveContent as WorldContentSceneRoot;
            Assert.IsNotNull(root);
            Assert.IsTrue(root.WorldObjects.activeSelf);
            Assert.IsTrue(root.LobbyObjects.activeSelf);
            Assert.IsFalse(root.PlayObjects.activeSelf);
            Assert.AreEqual(WorldContentPresentation.WorldAndLobby, _manager.DesiredPresentation);
            Assert.IsTrue(_manager.IsSelectedContentReady);
        }

        [Test]
        public async Task EnsureSelectedContentReadyAsync_WorldAndPlay_AppliesPlayPresentation()
        {
            await _manager.EnsureSelectedContentReadyAsync(WorldContentPresentation.WorldAndPlay);

            Assert.AreEqual(1, _sceneLoader.LoadCount);
            Assert.IsNotNull(_manager.ActiveContent);
            var root = _manager.ActiveContent as WorldContentSceneRoot;
            Assert.IsNotNull(root);
            Assert.IsTrue(root.WorldObjects.activeSelf);
            Assert.IsFalse(root.LobbyObjects.activeSelf);
            Assert.IsTrue(root.PlayObjects.activeSelf);
            Assert.AreEqual(WorldContentPresentation.WorldAndPlay, _manager.DesiredPresentation);
            Assert.IsTrue(_manager.IsSelectedContentReady);
        }

        [Test]
        public async Task EnsureSelectedContentReadyAsync_AlreadyReady_DoesNotDuplicateLoad()
        {
            await _manager.EnsureSelectedContentReadyAsync(WorldContentPresentation.WorldAndLobby);
            Assert.AreEqual(1, _sceneLoader.LoadCount);

            await _manager.EnsureSelectedContentReadyAsync(WorldContentPresentation.WorldAndLobby);
            Assert.AreEqual(1, _sceneLoader.LoadCount);
        }

        [Test]
        public async Task HandleSceneUnloaded_WhenDesiredPresentationSet_ClearsAndRecoversContent()
        {
            var testScene = EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity", OpenSceneMode.Additive);
            try
            {
                var contentRoot = _sceneLoader.CreateFakeContentRoot("default");
                _manager.SetActiveContentForTest(contentRoot, testScene);
                _manager.SetDesiredPresentationForTest(WorldContentPresentation.WorldAndLobby);

                _manager.HandleSceneUnloadedForTest(testScene);

                Assert.IsNull(_manager.ActiveContent);

                if (_manager.PendingContentRequestTask != null)
                {
                    await _manager.PendingContentRequestTask;
                }

                // Recovered
                Assert.IsNotNull(_manager.ActiveContent);
                Assert.AreEqual(1, _sceneLoader.LoadCount);
            }
            finally
            {
                if (testScene.IsValid() && testScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(testScene, true);
                }
            }
        }

        // --- Fakes ---

        private sealed class FakeSelectionStore : IWorldSelectionStore
        {
            public string SavedId;
            public bool HasSavedSelection => !string.IsNullOrEmpty(SavedId);
            public string GetSelectedWorldId(string defaultWorldId) => string.IsNullOrEmpty(SavedId) ? defaultWorldId : SavedId;
            public void SaveSelectedWorldId(string worldId) => SavedId = worldId;
        }

        private sealed class FakeSceneService : ISceneService
        {
            public bool IsTransitioning { get; set; }

            public Task LoadSceneAsync(SceneLoadRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task TransitionAdditiveAsync(AdditiveSceneTransitionRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public async Task TransitionAdditiveWithRevealGateAsync(
                AdditiveSceneTransitionRequest request,
                Func<CancellationToken, Task> beforeRevealAsync,
                CancellationToken cancellationToken = default)
            {
                if (beforeRevealAsync != null)
                {
                    await beforeRevealAsync(cancellationToken);
                }
            }
            public Task ReloadAdditiveSceneAsync(AdditiveSceneReloadRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task ReloadAdditiveSceneAsync(AdditiveSceneReloadRequest request, Func<CancellationToken, Task> beforeRevealAsync, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakeSceneLoader : IWorldContentSceneLoader, IDisposable
        {
            public bool FailOnLoad;
            public string LastLoadedPath;
            public WorldContentSceneRoot NextLoadedSceneRoot;
            public int LoadCount { get; private set; }
            private readonly List<GameObject> _createdObjects = new List<GameObject>();

            public WorldContentSceneRoot CreateFakeContentRoot(string worldId)
            {
                var go = new GameObject($"ContentRoot_{worldId}");
                var root = go.AddComponent<WorldContentSceneRoot>();
                var wg = new GameObject("WorldObjects"); wg.transform.SetParent(go.transform);
                var lg = new GameObject("LobbyObjects"); lg.transform.SetParent(go.transform);
                var pg = new GameObject("PlayObjects"); pg.transform.SetParent(go.transform);

                var exitView = lg.AddComponent<LobbyWorldButtonsExitView>();
                var fbPlay = CreateFakeFeedback(lg, "Play");
                var fbCustom = CreateFakeFeedback(lg, "Custom");
                var fbGameCenter = CreateFakeFeedback(lg, "GameCenter");
                var fbSettings = CreateFakeFeedback(lg, "Settings");
                exitView.FeedbackViews = new[] { fbPlay, fbCustom, fbGameCenter, fbSettings };

                var receiver = lg.AddComponent<LobbyWorldVisualSignalReceiver>();
                receiver.ExitView = exitView;
                receiver.Bindings = new[]
                {
                    new LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(LobbyWorldButtonAction.Play, fbPlay),
                    new LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(LobbyWorldButtonAction.Customization, fbCustom),
                    new LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(LobbyWorldButtonAction.GameCenter, fbGameCenter),
                    new LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(LobbyWorldButtonAction.Settings, fbSettings),
                };

                if (!ServiceLocator.TryGet<ILobbyWorldVisualSignalSource>(out var source))
                {
                    source = new DummySignalSource();
                    ServiceLocator.Register<ILobbyWorldVisualSignalSource>(source);
                }
                receiver.TryRegisterWithSource(source);

                var fogGo = new GameObject("TransitionVFX");
                fogGo.transform.SetParent(wg.transform);
                var fogView = fogGo.AddComponent<BlockBlast.Features.GameFlow.Play.PlayTableFogTransitionView>();
                var fogController = fogGo.AddComponent<BlockBlast.Features.GameFlow.Play.WorldPlayTransitionVfxController>();
                fogController.View = fogView;

                var scorePanel = new GameObject("ScorePanel");
                scorePanel.transform.SetParent(pg.transform);
                var scoreView = scorePanel.AddComponent<WorldScoreView>();
                var scoreTextGo = new GameObject("ScoreText");
                scoreTextGo.transform.SetParent(scorePanel.transform);
                var tmp = scoreTextGo.AddComponent<TMPro.TextMeshPro>();
                scoreView.ScoreText = tmp;

                var bestScoreTextGo = new GameObject("BestScoreText");
                bestScoreTextGo.transform.SetParent(scorePanel.transform);
                var bestTmp = bestScoreTextGo.AddComponent<TMPro.TextMeshPro>();
                scoreView.BestScoreText = bestTmp;

                var visualMgr = go.AddComponent<WorldVisualManager>();
                visualMgr.ConfigureForTest(receiver, fogController, scoreView);
                root.ConfigureForTest(worldId, wg, lg, pg, visualMgr);
                _createdObjects.Add(go);
                return root;
            }

            private LobbyWorldButtonFeedbackView CreateFakeFeedback(GameObject parent, string name)
            {
                var go = new GameObject($"FB_{name}");
                go.transform.SetParent(parent.transform);
                var fb = go.AddComponent<LobbyWorldButtonFeedbackView>();
                fb.AnimatedRoot = go.transform;
                fb.CaptureBaseState(force: true);
                return fb;
            }

            public Task<Scene> LoadAdditiveAsync(string scenePath, CancellationToken cancellationToken = default)
            {
                LoadCount++;
                if (FailOnLoad)
                {
                    throw new InvalidOperationException("Fake loader load failure.");
                }

                LastLoadedPath = scenePath;
                if (NextLoadedSceneRoot == null)
                {
                    NextLoadedSceneRoot = CreateFakeContentRoot("default");
                }
                // Return active scene for fake test environment
                return Task.FromResult(SceneManager.GetActiveScene());
            }

            public Task UnloadAsync(Scene scene, CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public void Dispose()
            {
                for (int i = 0; i < _createdObjects.Count; i++)
                {
                    if (_createdObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                    }
                }
                _createdObjects.Clear();
            }
        }

        private sealed class FakeContentScene : IWorldContentScene
        {
            public string WorldId { get; }
            public WorldContentPresentation CurrentPresentation { get; private set; } = WorldContentPresentation.None;
            public IWorldVisualManager VisualManager { get; set; }

            public FakeContentScene(string worldId)
            {
                WorldId = worldId;
            }

            public bool TrySetPresentation(WorldContentPresentation presentation, out string error)
            {
                CurrentPresentation = presentation;
                error = null;
                return true;
            }
        }

        private sealed class FakeVisualManager : IWorldVisualManager
        {
            public int LastImmediateScore { get; private set; } = -1;
            public int LastRunStartHighScore { get; private set; } = -1;
            public int ImmediateSetCount { get; private set; }
            public int RunStartSnapshotCount { get; private set; }
            public int LastPlayScore { get; private set; } = -1;
            public int LastGainedPoints { get; private set; } = -1;
            public int PlayScoreCount { get; private set; }
            public int ResetCount { get; private set; }

            public bool IsReadyFor(WorldContentPresentation presentation) => true;
            public bool TrySetPresentation(WorldContentPresentation presentation, out string error)
            {
                error = null;
                return true;
            }

            public void ApplyScoreSnapshot(in WorldScoreSnapshot snapshot)
            {
                LastImmediateScore = snapshot.CurrentScore;
                LastRunStartHighScore = snapshot.RunStartHighScore;
                ImmediateSetCount++;
                RunStartSnapshotCount++;
            }

            public void PlayScoreChanged(in WorldScoreChangedContext context)
            {
                LastPlayScore = context.CurrentScore;
                LastGainedPoints = context.GainedPoints;
                PlayScoreCount++;
            }

            public int GameOverCallCount { get; private set; }
            public int TableClearCallCount { get; private set; }

            public void PlayLineClear(in WorldLineClearContext context) { }
            public void PlayTableClear(in WorldTableClearContext context) => TableClearCallCount++;
            public void PlayComboChanged(in WorldComboContext context) { }
            public void PlayStressStateChanged(in WorldStressContext context) { }
            public void PlayGameOver() => GameOverCallCount++;
            public void ResetPresentation() => ResetCount++;
        }

        private sealed class FakeScoreService : IScoreService
        {
            public int CurrentScore { get; set; }
            public int HighScore { get; set; }
            public int RunStartHighScore { get; set; }
            public int CurrentCombo { get; set; }
            public int MaxCombo { get; set; }
            public bool IsPrewarmed { get; set; }
            public int TurnsRemaining { get; set; }

            public event Action<int, int> OnScoreChanged;
            public event Action<int> OnComboChanged;
            public event Action<int> OnHighScoreChanged;

            public void TriggerScoreChanged(int currentScore, int gainedPoints)
            {
                CurrentScore = currentScore;
                OnScoreChanged?.Invoke(currentScore, gainedPoints);
            }

            public void TriggerComboChanged(int combo)
            {
                CurrentCombo = combo;
                OnComboChanged?.Invoke(combo);
            }

            public void ResetScore()
            {
                CurrentScore = 0;
                CurrentCombo = 0;
                OnScoreChanged?.Invoke(0, 0);
                OnComboChanged?.Invoke(0);
            }
        }

        private sealed class FakeReactor : IWorldGameplayReactor
        {
            public int LineClearCallCount { get; private set; }
            public int TableClearCallCount { get; private set; }
            public int ComboCallCount { get; private set; }
            public int StressCallCount { get; private set; }
            public int GameOverCallCount { get; private set; }

            public void PlayLineClear(in WorldLineClearContext context) => LineClearCallCount++;
            public void PlayTableClear(in WorldTableClearContext context) => TableClearCallCount++;
            public void PlayComboChanged(in WorldComboContext context) => ComboCallCount++;
            public void PlayStressStateChanged(in WorldStressContext context) => StressCallCount++;
            public void PlayGameOver() => GameOverCallCount++;
            public void ResetPresentation() { }
        }

        private sealed class FakeSpawn : ISpawnService
        {
            public event Action OnNoMovesLeft;
            public event Action<BlockModel[], Vector3[]> OnBatchSpawned;

            public void TriggerGameOver() => OnNoMovesLeft?.Invoke();
            public void TriggerBatchSpawned() => OnBatchSpawned?.Invoke(Array.Empty<BlockModel>(), Array.Empty<Vector3>());

            public void SpawnBatch(int score) { }
            public void MarkSlotEmpty(int slotIndex) { }
            public bool TryReviveWithPlayableBatch() => true;
        }

        private sealed class FakeGrid : IGridService
        {
            public int GridWidth => 8;
            public int GridHeight => 8;
            public int OccupiedCellCount => 0;
            public float OccupancyRatio => 0.5f;

            public event Action<bool, List<CellPlacementData>> OnPreviewStateChanged;
            public event Action<List<CellPlacementData>> OnBlockPlaced;
            public event Action<List<int>, List<int>, List<Vector3>> OnLinesCleared;
            public event Action<List<int>, List<int>> OnPreviewLinesToClear;
            public event Action<int, int, bool> OnPlacementResolved;
            public event Action<bool> OnStressStateChanged;

            public void TriggerPlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear) =>
                OnPlacementResolved?.Invoke(tilesPlaced, totalLinesCleared, isAllClear);

            public Vector2Int GetGridPositionFromWorld(Vector3 worldPos) => Vector2Int.zero;
            public Vector3 GetWorldPositionFromGrid(Vector2Int gridPos) => Vector3.zero;
            public bool CanPlaceBlocks(List<CellPlacementData> cells) => true;
            public bool CanPlaceBlocks(List<Vector2Int> gridPositions) => true;
            public bool IsCellOccupied(int col, int row) => false;
            public void RequestPreview(List<CellPlacementData> cells) { }
            public void RequestPreview(List<Vector2Int> gridPositions) { }
            public void PlaceBlocks(List<CellPlacementData> cells) { }
            public void PlaceBlocks(List<Vector2Int> gridPositions) { }
        }

        private sealed class DummySignalSource : ILobbyWorldVisualSignalSource
        {
            public bool TryRegisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver) => true;
            public void UnregisterVisualReceiver(ILobbyWorldVisualSignalReceiver receiver) { }
        }

        private sealed class FakeWorldFogService : BlockBlast.Features.GameFlow.Play.IWorldPlayTransitionVfxService
        {
            public bool IsReady => true;
            public bool IsCovered { get; set; }
            public Task CoverTableAsync(System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task RevealTableAsync(System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void ResetImmediate() { }
        }
    }
}
