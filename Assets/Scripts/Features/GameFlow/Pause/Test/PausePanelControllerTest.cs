using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.State;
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
        private GameObject _worldBtnGo;
        private PlayWorldPauseButtonView _worldBtn;
        private BoxCollider _boxCollider;
        private GameObject _continueBtnGo;
        private GameObject _restartBtnGo;
        private GameObject _homeBtnGo;
        private GameObject _closeBtnGo;
        private Button _continueBtn;
        private Button _restartBtn;
        private Button _homeBtn;
        private Button _closeBtn;

        private FakeGameFlowStateService _flowService;
        private FakeVisualReceiver _receiver;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;

            _holderGo = new GameObject("PauseHolder") { hideFlags = HideFlags.HideAndDontSave };
            _view = _holderGo.AddComponent<PausePanelView>();
            _controller = _holderGo.AddComponent<PausePanelController>();

            _overlayGo = new GameObject("PauseOverlayRoot") { hideFlags = HideFlags.HideAndDontSave };
            _overlayGo.SetActive(false);

            _worldBtnGo = new GameObject("WorldButton_Pause") { hideFlags = HideFlags.HideAndDontSave };
            _boxCollider = _worldBtnGo.AddComponent<BoxCollider>();
            _worldBtn = _worldBtnGo.AddComponent<PlayWorldPauseButtonView>();
            _worldBtn.HitCollider = _boxCollider;

            _continueBtnGo = new GameObject("Button_Continue", typeof(Button)) { hideFlags = HideFlags.HideAndDontSave };
            _continueBtn = _continueBtnGo.GetComponent<Button>();

            _restartBtnGo = new GameObject("Button_Restart", typeof(Button)) { hideFlags = HideFlags.HideAndDontSave };
            _restartBtn = _restartBtnGo.GetComponent<Button>();

            _homeBtnGo = new GameObject("Button_Home", typeof(Button)) { hideFlags = HideFlags.HideAndDontSave };
            _homeBtn = _homeBtnGo.GetComponent<Button>();

            _closeBtnGo = new GameObject("Button_Close", typeof(Button)) { hideFlags = HideFlags.HideAndDontSave };
            _closeBtn = _closeBtnGo.GetComponent<Button>();

            _view.ConfigureForTest(_overlayGo, _continueBtn, _restartBtn, _homeBtn, _closeBtn);

            _flowService = new FakeGameFlowStateService { CurrentState = GameFlowStateId.Playing };
            _receiver = new FakeVisualReceiver();

            _controller.InitializeForTest(_view, _worldBtn, _flowService);
            _controller.TryRegisterVisualReceiver(_receiver);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_controller != null && _receiver != null)
            {
                _controller.UnregisterVisualReceiver(_receiver);
            }
            if (_holderGo != null) UnityEngine.Object.DestroyImmediate(_holderGo);
            if (_overlayGo != null) UnityEngine.Object.DestroyImmediate(_overlayGo);
            if (_worldBtnGo != null) UnityEngine.Object.DestroyImmediate(_worldBtnGo);
            if (_continueBtnGo != null) UnityEngine.Object.DestroyImmediate(_continueBtnGo);
            if (_restartBtnGo != null) UnityEngine.Object.DestroyImmediate(_restartBtnGo);
            if (_homeBtnGo != null) UnityEngine.Object.DestroyImmediate(_homeBtnGo);
            if (_closeBtnGo != null) UnityEngine.Object.DestroyImmediate(_closeBtnGo);
        }

        [Test]
        public void WorldPauseButton_Click_ShowsPausePanelView_EmitsSignal_AndDisablesCollider()
        {
            Assert.IsFalse(_view.IsVisible);
            Assert.IsTrue(_worldBtn.IsInteractable);
            Assert.AreEqual(0, _receiver.PressFeedbackCount);

            _controller.HandleWorldPauseClicked();

            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_worldBtn.IsInteractable);
            Assert.IsFalse(_boxCollider.enabled);
            Assert.AreEqual(1, _receiver.PressFeedbackCount);
            Assert.IsTrue(_continueBtn.interactable);
            Assert.IsTrue(_restartBtn.interactable);
            Assert.IsTrue(_homeBtn.interactable);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.Contains(GameFlowIntent.Pause, _flowService.ReceivedIntents);
        }

        [Test]
        public void WorldPauseButton_WhenPanelAlreadyVisible_ClickIsIgnored()
        {
            _controller.HandleWorldPauseClicked();
            Assert.AreEqual(1, _receiver.PressFeedbackCount);

            _controller.HandleWorldPauseClicked();
            Assert.AreEqual(1, _receiver.PressFeedbackCount);
        }

        [Test]
        public void Continue_Click_HidesPausePanelView_AndRestoresCollider()
        {
            _controller.HandleWorldPauseClicked();
            Assert.IsTrue(_view.IsVisible);
            Assert.IsFalse(_worldBtn.IsInteractable);

            _controller.HandleContinueRequested();

            Assert.IsFalse(_view.IsVisible);
            Assert.IsTrue(_worldBtn.IsInteractable);
            Assert.IsTrue(_boxCollider.enabled);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.Contains(GameFlowIntent.Resume, _flowService.ReceivedIntents);
        }

        [Test]
        public void Restart_Click_SendsRestartPlayIntent_AndDisablesButtonsAndHitbox()
        {
            _controller.HandleWorldPauseClicked();
            _controller.HandleRestartRequested();

            Assert.Contains(GameFlowIntent.RestartPlay, _flowService.ReceivedIntents);
            Assert.IsFalse(_worldBtn.IsInteractable);
        }

        [Test]
        public void Home_Click_SendsReturnHomeIntent_AndDisablesButtonsAndHitbox()
        {
            _controller.HandleWorldPauseClicked();
            _controller.HandleHomeRequested();

            Assert.Contains(GameFlowIntent.ReturnHome, _flowService.ReceivedIntents);
            Assert.IsFalse(_worldBtn.IsInteractable);
        }

        [Test]
        public void TransitionInProgress_IgnoresFurtherActionClicks()
        {
            _controller.HandleWorldPauseClicked();
            _flowService.IsTransitioning = true;
            _flowService.ReceivedIntents.Clear();

            _controller.HandleRestartRequested();
            _controller.HandleHomeRequested();

            Assert.AreEqual(0, _flowService.ReceivedIntents.Count);
        }

        [Test]
        public void VisualReceiver_RegistrationAndUnregistration_WorksAsExpected()
        {
            var secondReceiver = new FakeVisualReceiver();
            bool registered = _controller.TryRegisterVisualReceiver(secondReceiver);
            Assert.IsFalse(registered, "Should reject second receiver when one is active");

            _controller.UnregisterVisualReceiver(_receiver);
            Assert.IsNull(_controller.ActiveVisualReceiver);

            bool registeredNow = _controller.TryRegisterVisualReceiver(secondReceiver);
            Assert.IsTrue(registeredNow, "Should accept new receiver after old one unregisters");
        }

        [Test]
        public void StateChanged_SynchronizesView_AndSetsTimeScale()
        {
            _controller.Synchronize(GameFlowStateId.Paused);
            Assert.IsTrue(_view.IsVisible);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(_worldBtn.IsInteractable);

            _controller.Synchronize(GameFlowStateId.Playing);
            Assert.IsFalse(_view.IsVisible);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(_worldBtn.IsInteractable);
        }

        private sealed class FakeVisualReceiver : IPlayWorldPauseVisualSignalReceiver
        {
            public int PressFeedbackCount { get; private set; }
            public int ResetCount { get; private set; }

            public void PlayPressFeedback()
            {
                PressFeedbackCount++;
            }

            public void ResetImmediate()
            {
                ResetCount++;
            }
        }
    }
}
