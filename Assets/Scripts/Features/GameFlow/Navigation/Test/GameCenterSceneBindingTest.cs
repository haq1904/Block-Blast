using System.Collections.Generic;
using BlockBlast.Features.Lobby.GameCenter;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class GameCenterSceneBindingTest
    {
        private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";
        private Scene _loadedScene;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path == LobbyScenePath)
            {
                _loadedScene = active;
            }
            else
            {
                _loadedScene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive);
            }
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_loadedScene.isLoaded && SceneManager.sceneCount > 1)
            {
                EditorSceneManager.CloseScene(_loadedScene, true);
            }
        }

        [Test]
        public void GameCenterPanel_HasAllRequiredControllersAndView()
        {
            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel, "GameCenterPanel must have LobbyGameCenterPanelView.");

            var dataCtrl = panel.GetComponent<LobbyGameCenterDataController>();
            Assert.IsNotNull(dataCtrl, "GameCenterPanel must have LobbyGameCenterDataController.");
            Assert.AreEqual(panel, dataCtrl.PanelView, "DataController PanelView reference must match.");
        }

        [Test]
        public void GameCenterPanel_BackButton_IsValidAndMeetsTouchTarget()
        {
            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel);
            Assert.IsNotNull(panel.BackButton, "BackButton on LobbyGameCenterPanelView must not be null.");

            // Must belong to GameCenterPanel path, not Account Conflict modal
            Assert.IsTrue(panel.BackButton.transform.IsChildOf(panel.transform), "BackButton must be a child of GameCenterPanel.");
            Assert.AreNotEqual("Button_Back", panel.BackButton.gameObject.name, "Must not reference the Account Conflict modal's Button_Back.");

            var rt = panel.BackButton.GetComponent<RectTransform>();
            Assert.IsNotNull(rt);
            Assert.GreaterOrEqual(rt.sizeDelta.x, 88f, "BackButton width must be >= 88 for touch accessibility.");
            Assert.GreaterOrEqual(rt.sizeDelta.y, 88f, "BackButton height must be >= 88 for touch accessibility.");

            var img = panel.BackButton.GetComponent<Image>();
            Assert.IsNotNull(img);
            Assert.IsTrue(img.raycastTarget, "BackButton Image must have raycastTarget = true.");
            Assert.IsNotNull(img.sprite, "BackButton Image must have a sprite assigned.");
            Assert.AreEqual("btn_icon_close_0", img.sprite.name, "Game Center Exit button must use btn_icon_close sprite.");
            Assert.AreEqual(Image.Type.Simple, img.type, "Game Center Exit button Image type must be Simple.");
            Assert.IsTrue(img.preserveAspect, "Game Center Exit button Image must preserve aspect.");
            Assert.AreEqual(Selectable.Transition.None, panel.BackButton.transition, "Game Center Exit button should rely on UIButtonFeedbackView punch instead of tint transition.");

            var feedbackView = panel.BackButton.GetComponent<BlockBlast.Features.UI.Animation.UIButtonFeedbackView>();
            Assert.IsNotNull(feedbackView, "Game Center Exit button must have UIButtonFeedbackView.");

            var clickSfxView = panel.BackButton.GetComponent<BlockBlast.Features.UI.Audio.UIButtonClickSfxView>();
            Assert.IsNotNull(clickSfxView, "Game Center Exit button must have UIButtonClickSfxView.");
            Assert.AreSame(panel.BackButton, clickSfxView.TargetButton, "UIButtonClickSfxView must reference BackButton.");
        }

        [Test]
        public void GameCenterPanel_RecentBars_WiredWithExactlySevenSlots()
        {
            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel);

            var so = new SerializedObject(panel);
            var recentProp = so.FindProperty("_recentBars");
            Assert.IsNotNull(recentProp, "RecentBars property must exist.");
            Assert.AreEqual(7, recentProp.arraySize, "Must have exactly 7 recent bar bindings.");

            for (int i = 0; i < 7; i++)
            {
                var elem = recentProp.GetArrayElementAtIndex(i);
                var scoreText = elem.FindPropertyRelative("_scoreText").objectReferenceValue;
                var fillBar = elem.FindPropertyRelative("_fillBar").objectReferenceValue;
                Assert.IsNotNull(scoreText, $"Recent bar ScoreText at slot {i} must be wired.");
                Assert.IsNotNull(fillBar, $"Recent bar FillBar at slot {i} must be wired.");
            }
        }

        [Test]
        public void GameCenterPanel_AchievementTemplateAndContainer_AreValid()
        {
            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel);

            var so = new SerializedObject(panel);
            var templateObj = so.FindProperty("_achievementRowTemplate").objectReferenceValue as Component;
            Assert.IsNotNull(templateObj, "AchievementRowTemplate must be wired.");
            Assert.IsFalse(templateObj.gameObject.activeSelf, "AchievementRowTemplate must be disabled as a template.");

            var templateSo = new SerializedObject(templateObj);
            Assert.IsNotNull(templateSo.FindProperty("_titleText").objectReferenceValue, "Template TitleText must be wired.");
            Assert.IsNotNull(templateSo.FindProperty("_descriptionText").objectReferenceValue, "Template DescriptionText must be wired.");
            Assert.IsNotNull(templateSo.FindProperty("_progressText").objectReferenceValue, "Template ProgressText must be wired.");
            Assert.IsNotNull(templateSo.FindProperty("_fillBar").objectReferenceValue, "Template FillBar must be wired.");
            Assert.IsNotNull(templateSo.FindProperty("_completedBadge").objectReferenceValue, "Template CompletedBadge must be wired.");
            Assert.IsNotNull(templateSo.FindProperty("_iconImage").objectReferenceValue, "Template IconImage must be wired.");
        }

        [Test]
        public void GameCenterPanel_DimmerTabsAndScrollViews_AreConfiguredCorrectly()
        {
            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel);

            Assert.IsNotNull(panel.DimmerButton, "DimmerButton must be wired for outside-tap close.");
            var dimmerImg = panel.DimmerButton.GetComponent<Image>();
            Assert.IsNotNull(dimmerImg);
            Assert.IsTrue(dimmerImg.raycastTarget, "DimmerButton must block background input.");
            Assert.AreEqual(0f, dimmerImg.color.a, 0.01f, "DimmerButton must be transparent (alpha 0) per design.");

            Assert.IsNotNull(panel.StatsTabButton, "StatsTabButton must be wired.");
            Assert.IsNotNull(panel.AchievementsTabButton, "AchievementsTabButton must be wired.");
            Assert.GreaterOrEqual(panel.StatsTabButton.GetComponent<RectTransform>().rect.height, 88f, "StatsTabButton height >= 88.");
            Assert.GreaterOrEqual(panel.AchievementsTabButton.GetComponent<RectTransform>().rect.height, 88f, "AchievementsTabButton height >= 88.");

            Assert.IsNotNull(panel.StatsScrollRect, "StatsScrollRect must be wired.");
            Assert.IsNotNull(panel.AchievementsScrollRect, "AchievementsScrollRect must be wired.");
            Assert.IsNotNull(panel.StatusText, "StatusText must be wired.");
        }

        [Test]
        public void GameCenterPanel_MergedIntoSharedLobbySettingsCanvas_AndNoLegacyCanvasRemains()
        {
            var roots = _loadedScene.GetRootGameObjects();
            bool hasLegacyCanvas = false;
            bool hasSharedCanvas = false;
            foreach (var r in roots)
            {
                if (r.name == "Canvas_GameCenter") hasLegacyCanvas = true;
                if (r.name == "Canvas_LobbySettingsCamera") hasSharedCanvas = true;
            }

            Assert.IsFalse(hasLegacyCanvas, "Legacy Canvas_GameCenter must be removed after canvas merge.");
            Assert.IsTrue(hasSharedCanvas, "Canvas_LobbySettingsCamera must exist.");

            var panel = FindInScene<LobbyGameCenterPanelView>(_loadedScene);
            Assert.IsNotNull(panel);
            Assert.AreEqual("Canvas_LobbySettingsCamera", panel.transform.parent.name, "GameCenterPanel must be parented under Canvas_LobbySettingsCamera.");
            var rt = panel.GetComponent<RectTransform>();
            Assert.AreEqual(Vector2.zero, rt.anchorMin);
            Assert.AreEqual(Vector2.one, rt.anchorMax);

            var panelSo = new SerializedObject(panel);
            Assert.IsNotNull(panelSo.FindProperty("_achievementSummaryCountText").objectReferenceValue);
            Assert.IsNotNull(panelSo.FindProperty("_achievementSummaryFillBar").objectReferenceValue);
            Assert.IsNotNull(panelSo.FindProperty("_statsTabLabel").objectReferenceValue);
            Assert.IsNotNull(panelSo.FindProperty("_achievementsTabLabel").objectReferenceValue);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            var queue = new Queue<Transform>();
            foreach (var r in roots) queue.Enqueue(r.transform);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                var comp = cur.GetComponent<T>();
                if (comp != null) return comp;
                for (int i = 0; i < cur.childCount; i++) queue.Enqueue(cur.GetChild(i));
            }
            return null;
        }
    }
}
