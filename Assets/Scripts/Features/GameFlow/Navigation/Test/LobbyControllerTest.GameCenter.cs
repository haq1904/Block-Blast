using BlockBlast.Features.Lobby;
using BlockBlast.Features.Lobby.GameCenter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    public partial class LobbyControllerTest
    {
        [Test]
        public void GameCenter_OpenGameCenter_ShowsPanelAndLocksWorldButtons()
        {
            _controller.OpenGameCenter();

            Assert.IsTrue(_gameCenterPanel.gameObject.activeSelf, "GameCenter panel must be active after OpenGameCenter.");
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsFalse(_controller.WorldButtons[i].HitCollider.enabled, $"Button {i} should be disabled when GameCenter is open.");
            }
        }

        [Test]
        public void GameCenter_BackRequested_ClosesGameCenterAndRestoresColliders()
        {
            var backBtnObj = new GameObject("BackBtn");
            _createdObjects.Add(backBtnObj);
            var backBtn = backBtnObj.AddComponent<Button>();
            _gameCenterPanel.SetReferences(backBtn);

            _controller.OpenGameCenter();
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsFalse(_controller.WorldButtons[i].HitCollider.enabled);
            }

            backBtn.onClick.Invoke();
            DG.Tweening.DOTween.CompleteAll();

            Assert.IsFalse(_gameCenterPanel.gameObject.activeSelf, "GameCenter panel must be hidden after back requested.");
            for (int i = 0; i < _controller.WorldButtons.Length; i++)
            {
                Assert.IsTrue(_controller.WorldButtons[i].HitCollider.enabled, $"Button {i} should be restored after clicking GameCenter back.");
            }
        }

        [Test]
        public void GameCenterPanel_BackButton_EmitsBackRequested()
        {
            var panelGo = new GameObject("TestGameCenterPanel");
            _createdObjects.Add(panelGo);
            panelGo.AddComponent<CanvasGroup>();
            var panelView = panelGo.AddComponent<LobbyGameCenterPanelView>();

            var backBtnObj = new GameObject("BackBtn");
            _createdObjects.Add(backBtnObj);
            var backBtn = backBtnObj.AddComponent<Button>();

            panelView.SetReferences(backBtn);

            int backCount = 0;
            panelView.BackRequested += () => backCount++;

            backBtn.onClick.Invoke();
            Assert.AreEqual(1, backCount, "Back button must emit BackRequested.");
        }

        [Test]
        public void GameCenter_Lifecycle_DoesNotEmitDuplicateEvents()
        {
            var panelGo = new GameObject("TestGameCenterPanel");
            _createdObjects.Add(panelGo);
            panelGo.AddComponent<CanvasGroup>();
            var panelView = panelGo.AddComponent<LobbyGameCenterPanelView>();

            var backBtnObj = new GameObject("BackBtn");
            _createdObjects.Add(backBtnObj);
            var backBtn = backBtnObj.AddComponent<Button>();

            panelView.SetReferences(backBtn);
            panelView.SetReferences(backBtn);

            int backCount = 0;
            panelView.BackRequested += () => backCount++;

            backBtn.onClick.Invoke();
            Assert.AreEqual(1, backCount, "Repeated SetReferences must not produce duplicate back events on back click.");

            int openCount = 0;
            panelView.Opened += () => openCount++;
            panelView.Show(0f);
            panelView.Show(0f); // repeated Show while already opened
            Assert.AreEqual(1, openCount, "Repeated Show while open must not emit duplicate Opened events.");
        }
    }
}
