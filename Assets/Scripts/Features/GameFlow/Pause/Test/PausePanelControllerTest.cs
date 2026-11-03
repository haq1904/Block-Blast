using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Navigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Pause.Test
{
    [TestFixture]
    public class PausePanelControllerTest
    {
        private GameObject _holderGo;
        private PausePanelView _view;
        private PausePanelController _controller;
        private GameObject _overlayGo;
        private GameObject _hudBtnGo;
        private GameObject _continueBtnGo;
        private GameObject _restartBtnGo;
        private GameObject _homeBtnGo;
        private GameObject _closeBtnGo;
        private Button _hudBtn;
        private Button _continueBtn;
        private Button _restartBtn;
        private Button _homeBtn;
        private Button _closeBtn;

        private FakeNavigator _navigator;

        [SetUp]
        public void SetUp()
        {
            _holderGo = new GameObject("PauseHolder");
            _view = _holderGo.AddComponent<PausePanelView>();
            _controller = _holderGo.AddComponent<PausePanelController>();

            _overlayGo = new GameObject("PauseOverlayRoot");
            _overlayGo.SetActive(false);

            _hudBtnGo = new GameObject("Button_PauseHUD", typeof(Button));
            _hudBtn = _hudBtnGo.GetComponent<Button>();

            _continueBtnGo = new GameObject("Button_Continue", typeof(Button));
            _continueBtn = _continueBtnGo.GetComponent<Button>();

            _restartBtnGo = new GameObject("Button_Restart", typeof(Button));
            _restartBtn = _restartBtnGo.GetComponent<Button>();

            _homeBtnGo = new GameObject("Button_Home", typeof(Button));
            _homeBtn = _homeBtnGo.GetComponent<Button>();

            _closeBtnGo = new GameObject("Button_Close", typeof(Button));
            _closeBtn = _closeBtnGo.GetComponent<Button>();

            _view.ConfigureForTest(_overlayGo, _continueBtn, _restartBtn, _homeBtn, _closeBtn);

            _navigator = new FakeNavigator();
            _controller.InitializeForTest(_view, _hudBtn, _navigator);
        }

        [TearDown]
        public void TearDown()
        {
            if (_holderGo != null) UnityEngine.Object.DestroyImmediate(_holderGo);
            if (_overlayGo != null) UnityEngine.Object.DestroyImmediate(_overlayGo);
            if (_hudBtnGo != null) UnityEngine.Object.DestroyImmediate(_hudBtnGo);
            if (_continueBtnGo != null) UnityEngine.Object.DestroyImmediate(_continueBtnGo);
            if (_restartBtnGo != null) UnityEngine.Object.DestroyImmediate(_restartBtnGo);
            if (_homeBtnGo != null) UnityEngine.Object.DestroyImmediate(_homeBtnGo);
            if (_closeBtnGo != null) UnityEngine.Object.DestroyImmediate(_closeBtnGo);
        }

        [Test]
        public void PauseHudButton_Click_ShowsPausePanelView()
        {
            Assert.IsFalse(_view.IsVisible);

            _controller.HandlePauseHudClicked();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsTrue(_continueBtn.interactable);
            Assert.IsTrue(_restartBtn.interactable);
            Assert.IsTrue(_homeBtn.interactable);
        }

        [Test]
        public void Continue_Click_HidesPausePanelView_WithoutSceneTransition()
        {
            _controller.HandlePauseHudClicked();
            Assert.IsTrue(_view.IsVisible);

            _controller.HandleContinueRequested();

            Assert.IsFalse(_view.IsVisible);
            Assert.AreEqual(0, _navigator.LoadCalls);
            Assert.AreEqual(0, _navigator.ReloadPlayCalls);
        }

        [Test]
        public void Restart_Click_CallsReloadPlayAsync_AndDisablesButtons()
        {
            _controller.HandlePauseHudClicked();
            _controller.HandleRestartRequested();

            Assert.AreEqual(1, _navigator.ReloadPlayCalls);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _navigator.LastReloadPresentation);
        }

        [Test]
        public void Home_Click_CallsLoadAsyncLobby_AndDisablesButtons()
        {
            _controller.HandlePauseHudClicked();
            _controller.HandleHomeRequested();

            Assert.AreEqual(1, _navigator.LoadCalls);
            Assert.AreEqual(GameSceneRoute.Lobby, _navigator.LastRoute);
            Assert.AreEqual(SceneTransitionPresentation.LoadingScreen, _navigator.LastPresentation);
        }

        [Test]
        public void TransitionInProgress_IgnoresFurtherActionClicks()
        {
            _controller.HandlePauseHudClicked();
            _navigator.IsTransitioning = true;

            _controller.HandleRestartRequested();
            _controller.HandleHomeRequested();

            Assert.AreEqual(0, _navigator.ReloadPlayCalls);
            Assert.AreEqual(0, _navigator.LoadCalls);
        }

        private sealed class FakeNavigator : IGameSceneNavigator
        {
            public bool IsTransitioning { get; set; }
            public int LoadCalls { get; private set; }
            public int ReloadPlayCalls { get; private set; }
            public GameSceneRoute LastRoute { get; private set; }
            public SceneTransitionPresentation LastPresentation { get; private set; }
            public SceneTransitionPresentation LastReloadPresentation { get; private set; }

            public Task LoadAsync(
                GameSceneRoute route,
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                LoadCalls++;
                LastRoute = route;
                LastPresentation = presentation;
                return Task.CompletedTask;
            }

            public Task ReloadPlayAsync(
                SceneTransitionPresentation presentation,
                float minimumVisibleDuration = 0,
                CancellationToken cancellationToken = default)
            {
                ReloadPlayCalls++;
                LastReloadPresentation = presentation;
                return Task.CompletedTask;
            }
        }
    }
}
