using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldContentSceneRootTest
    {
        private GameObject _rootGo;
        private WorldContentSceneRoot _root;
        private GameObject _worldGroup;
        private GameObject _lobbyGroup;
        private GameObject _playGroup;
        private WorldVisualManager _visualManager;

        [SetUp]
        public void SetUp()
        {
            _rootGo = new GameObject("WorldContentRoot");
            _root = _rootGo.AddComponent<WorldContentSceneRoot>();

            _worldGroup = new GameObject("WorldObjects");
            _worldGroup.transform.SetParent(_rootGo.transform);

            _lobbyGroup = new GameObject("LobbyObjects");
            _lobbyGroup.transform.SetParent(_rootGo.transform);

            _playGroup = new GameObject("PlayObjects");
            _playGroup.transform.SetParent(_rootGo.transform);

            _visualManager = _rootGo.AddComponent<WorldVisualManager>();

            _root.ConfigureForTest("test_world", _worldGroup, _lobbyGroup, _playGroup, _visualManager);
        }

        [TearDown]
        public void TearDown()
        {
            if (_rootGo != null)
            {
                Object.DestroyImmediate(_rootGo);
            }
            ServiceLocator.ClearAll();
        }

        [Test]
        public void SetPresentation_WorldAndLobby_ActivatesWorldAndLobbyOnly()
        {
            _root.SetPresentation(WorldContentPresentation.WorldAndLobby);

            Assert.IsTrue(_worldGroup.activeSelf);
            Assert.IsTrue(_lobbyGroup.activeSelf);
            Assert.IsFalse(_playGroup.activeSelf);
        }

        [Test]
        public void SetPresentation_WorldAndPlay_ActivatesWorldAndPlayOnly()
        {
            _root.SetPresentation(WorldContentPresentation.WorldAndPlay);

            Assert.IsTrue(_worldGroup.activeSelf);
            Assert.IsFalse(_lobbyGroup.activeSelf);
            Assert.IsTrue(_playGroup.activeSelf);
        }

        [Test]
        public void SetPresentation_None_DeactivatesAllThreeGroups()
        {
            _root.SetPresentation(WorldContentPresentation.None);

            Assert.IsFalse(_worldGroup.activeSelf);
            Assert.IsFalse(_lobbyGroup.activeSelf);
            Assert.IsFalse(_playGroup.activeSelf);
        }

        [Test]
        public void TrySetPresentation_WithNullGroup_ReturnsFalse()
        {
            _root.ConfigureForTest("test_world", null, _lobbyGroup, _playGroup, _visualManager);

            bool success = _root.TrySetPresentation(WorldContentPresentation.WorldAndLobby, out var error);

            Assert.IsFalse(success);
            Assert.IsNotNull(error);
        }

        [Test]
        public void TrySetPresentation_WhenDestroyed_ReturnsFalse_WithSafeError()
        {
            var targetRoot = _root;
            Object.DestroyImmediate(_rootGo);
            _rootGo = null;

            bool success = targetRoot.TrySetPresentation(WorldContentPresentation.WorldAndLobby, out var error);

            Assert.IsFalse(success);
            Assert.AreEqual("World content root was destroyed.", error);
        }

        [Test]
        public void TrySetPresentation_WithoutVisualManager_ReturnsFalse()
        {
            if (_visualManager != null)
            {
                Object.DestroyImmediate(_visualManager);
            }
            _root.ConfigureForTest("test_world", _worldGroup, _lobbyGroup, _playGroup, null);

            bool success = _root.TrySetPresentation(WorldContentPresentation.WorldAndPlay, out var error);

            Assert.IsFalse(success);
            Assert.IsNotNull(error);
            StringAssert.Contains("missing IWorldVisualManager", error);
        }

        [Test]
        public void TrySetPresentation_WorldAndPlay_WhenNotReady_ReturnsFalse()
        {
            // _visualManager has no score view configured yet, so not ready
            bool success = _root.TrySetPresentation(WorldContentPresentation.WorldAndPlay, out var error);

            Assert.IsFalse(success);
            Assert.IsNotNull(error);
        }

        [Test]
        public void TrySetPresentation_WorldAndPlay_WhenReady_Succeeds()
        {
            var scoreView = CreateValidScoreView(_playGroup);
            _visualManager.ConfigureForTest(scoreView: scoreView);

            bool success = _root.TrySetPresentation(WorldContentPresentation.WorldAndPlay, out var error);

            Assert.IsTrue(success);
            Assert.IsNull(error);
            Assert.IsTrue(_worldGroup.activeSelf);
            Assert.IsFalse(_lobbyGroup.activeSelf);
            Assert.IsTrue(_playGroup.activeSelf);
        }

        [Test]
        public void TrySetPresentation_WorldAndLobby_WhenReady_Succeeds()
        {
            var receiver = CreateConfiguredReceiver(_lobbyGroup);
            var fogGo = new GameObject("TransitionVFX");
            fogGo.transform.SetParent(_worldGroup.transform);
            var fogView = fogGo.AddComponent<BlockBlast.Features.GameFlow.Play.PlayTableFogTransitionView>();
            var fogController = fogGo.AddComponent<BlockBlast.Features.GameFlow.Play.WorldPlayTransitionVfxController>();
            fogController.View = fogView;

            _visualManager.ConfigureForTest(visualReceiver: receiver, fogController: fogController);

            bool success = _root.TrySetPresentation(WorldContentPresentation.WorldAndLobby, out var error);

            Assert.IsTrue(success);
            Assert.IsNull(error);
            Assert.IsTrue(_worldGroup.activeSelf);
            Assert.IsTrue(_lobbyGroup.activeSelf);
            Assert.IsFalse(_playGroup.activeSelf);
        }

        [Test]
        public void SetPresentation_WhenDestroyed_DoesNotThrow()
        {
            var targetRoot = _root;
            Object.DestroyImmediate(_rootGo);
            _rootGo = null;

            Assert.DoesNotThrow(() => targetRoot.SetPresentation(WorldContentPresentation.WorldAndLobby));
        }

        private BlockBlast.Features.ScoreSystem.WorldScoreView CreateValidScoreView(GameObject parent)
        {
            var viewGo = new GameObject("ScorePanel") { hideFlags = HideFlags.HideAndDontSave };
            viewGo.transform.SetParent(parent.transform);
            var view = viewGo.AddComponent<BlockBlast.Features.ScoreSystem.WorldScoreView>();

            var textGo = new GameObject("ScoreText") { hideFlags = HideFlags.HideAndDontSave };
            textGo.transform.SetParent(viewGo.transform);
            var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
            view.ScoreText = tmp;

            var bestTextGo = new GameObject("BestScoreText") { hideFlags = HideFlags.HideAndDontSave };
            bestTextGo.transform.SetParent(viewGo.transform);
            var bestTmp = bestTextGo.AddComponent<TMPro.TextMeshPro>();
            view.BestScoreText = bestTmp;
            return view;
        }

        private BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver CreateConfiguredReceiver(GameObject parent)
        {
            var exitView = parent.AddComponent<BlockBlast.Features.Lobby.LobbyWorldButtonsExitView>();
            var fbPlay = CreateFeedback(parent, "Play");
            var fbCustom = CreateFeedback(parent, "Custom");
            var fbGameCenter = CreateFeedback(parent, "GameCenter");
            var fbSettings = CreateFeedback(parent, "Settings");
            exitView.FeedbackViews = new[] { fbPlay, fbCustom, fbGameCenter, fbSettings };

            var receiver = parent.AddComponent<BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver>();
            receiver.ExitView = exitView;
            receiver.Bindings = new[]
            {
                new BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(BlockBlast.Features.Lobby.LobbyWorldButtonAction.Play, fbPlay),
                new BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(BlockBlast.Features.Lobby.LobbyWorldButtonAction.Customization, fbCustom),
                new BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(BlockBlast.Features.Lobby.LobbyWorldButtonAction.GameCenter, fbGameCenter),
                new BlockBlast.Features.Lobby.LobbyWorldVisualSignalReceiver.ActionFeedbackBinding(BlockBlast.Features.Lobby.LobbyWorldButtonAction.Settings, fbSettings),
            };

            var source = new DummySignalSource();
            ServiceLocator.Register<BlockBlast.Features.Lobby.ILobbyWorldVisualSignalSource>(source);
            receiver.TryRegisterWithSource(source);
            return receiver;
        }

        private BlockBlast.Features.Lobby.LobbyWorldButtonFeedbackView CreateFeedback(GameObject parent, string name)
        {
            var go = new GameObject($"FB_{name}");
            go.transform.SetParent(parent.transform);
            var fb = go.AddComponent<BlockBlast.Features.Lobby.LobbyWorldButtonFeedbackView>();
            fb.AnimatedRoot = go.transform;
            fb.CaptureBaseState(force: true);
            return fb;
        }

        private sealed class DummySignalSource : BlockBlast.Features.Lobby.ILobbyWorldVisualSignalSource
        {
            public bool TryRegisterVisualReceiver(BlockBlast.Features.Lobby.ILobbyWorldVisualSignalReceiver receiver) => true;
            public void UnregisterVisualReceiver(BlockBlast.Features.Lobby.ILobbyWorldVisualSignalReceiver receiver) { }
        }
    }
}
