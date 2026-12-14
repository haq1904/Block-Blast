using System.Collections.Generic;
using BlockBlast.Core.Persistence;
using BlockBlast.Features.BlockSystem;
using BlockBlast.Features.GameFlow.Pause;
using BlockBlast.Features.GameFlow.State;
using BlockBlast.Features.Lobby;
using BlockBlast.Features.Lobby.GameCenter;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public sealed class DragSettingsAndSensitivityTest
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        private sealed class FakeKeyValueStore : IKeyValueStore
        {
            private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
            private readonly Dictionary<string, string> _strings = new Dictionary<string, string>();
            public int SaveCallCount { get; private set; }

            public bool HasKey(string key) => _ints.ContainsKey(key) || _strings.ContainsKey(key);

            public int GetInt(string key, int defaultValue = 0) =>
                _ints.TryGetValue(key, out int value) ? value : defaultValue;

            public void SetInt(string key, int value) => _ints[key] = value;

            public string GetString(string key, string defaultValue = null) =>
                _strings.TryGetValue(key, out string value) ? value : defaultValue;

            public void SetString(string key, string value) => _strings[key] = value;

            public void DeleteKey(string key)
            {
                _ints.Remove(key);
                _strings.Remove(key);
            }

            public void Save() => SaveCallCount++;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ClearAll();
            Time.timeScale = 1f;
            _createdObjects.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            DG.Tweening.DOTween.KillAll();
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            ServiceLocator.ClearAll();
        }

        private GameObject Track(GameObject go)
        {
            _createdObjects.Add(go);
            return go;
        }

        // --- DragSettingsService ---

        [Test]
        public void DragSettingsService_DefaultState_IsOneXAndClean()
        {
            var store = new FakeKeyValueStore();
            var service = new DragSettingsService(store);
            service.LoadAndApply();

            Assert.AreEqual(1.0f, service.DragSensitivity, 0.0001f);
            Assert.AreEqual(0.25f, service.NormalizedSensitivity, 0.0001f);
            Assert.AreEqual(0.75f, service.MinSensitivity, 0.0001f);
            Assert.AreEqual(1.75f, service.MaxSensitivity, 0.0001f);
            Assert.IsFalse(service.IsDirty);
            Assert.AreEqual(0, store.SaveCallCount);
        }

        [Test]
        public void DragSettingsService_QuantizesToFiveHundredthsAndClampsBounds()
        {
            var store = new FakeKeyValueStore();
            var service = new DragSettingsService(store);

            service.SetDragSensitivity(1.23f);
            Assert.AreEqual(1.25f, service.DragSensitivity, 0.0001f);

            service.SetDragSensitivity(1.22f);
            Assert.AreEqual(1.20f, service.DragSensitivity, 0.0001f);

            service.SetDragSensitivity(0.10f);
            Assert.AreEqual(0.75f, service.DragSensitivity, 0.0001f);

            service.SetDragSensitivity(3.50f);
            Assert.AreEqual(1.75f, service.DragSensitivity, 0.0001f);

            service.SetDragSensitivity(float.NaN);
            Assert.AreEqual(1.00f, service.DragSensitivity, 0.0001f);
        }

        [Test]
        public void DragSettingsService_NormalizedRoundTrip_MapsAccurately()
        {
            var store = new FakeKeyValueStore();
            var service = new DragSettingsService(store);

            service.SetNormalizedSensitivity(0f);
            Assert.AreEqual(0.75f, service.DragSensitivity, 0.0001f);
            Assert.AreEqual(0f, service.NormalizedSensitivity, 0.0001f);

            service.SetNormalizedSensitivity(0.5f);
            Assert.AreEqual(1.25f, service.DragSensitivity, 0.0001f);
            Assert.AreEqual(0.5f, service.NormalizedSensitivity, 0.0001f);

            service.SetNormalizedSensitivity(1f);
            Assert.AreEqual(1.75f, service.DragSensitivity, 0.0001f);
            Assert.AreEqual(1f, service.NormalizedSensitivity, 0.0001f);
        }

        [Test]
        public void DragSettingsService_PersistsOnFlush_LoadsOnNewInstance_AndDeduplicatesEvents()
        {
            var store = new FakeKeyValueStore();
            var service = new DragSettingsService(store);
            int changeCount = 0;
            float lastNotified = 0f;
            service.DragSensitivityChanged += value =>
            {
                changeCount++;
                lastNotified = value;
            };

            // Same quantized value as default -> no event, not dirty
            service.SetDragSensitivity(1.01f);
            Assert.AreEqual(0, changeCount);
            Assert.IsFalse(service.IsDirty);

            service.SetDragSensitivity(1.50f);
            Assert.AreEqual(1, changeCount);
            Assert.AreEqual(1.50f, lastNotified, 0.0001f);
            Assert.IsTrue(service.IsDirty);
            Assert.AreEqual(0, store.SaveCallCount);

            service.Flush();
            Assert.IsFalse(service.IsDirty);
            Assert.AreEqual(1, store.SaveCallCount);

            // Second flush while clean is a no-op
            service.Flush();
            Assert.AreEqual(1, store.SaveCallCount);

            var reloaded = new DragSettingsService(store);
            reloaded.LoadAndApply();
            Assert.AreEqual(1.50f, reloaded.DragSensitivity, 0.0001f);

            service.ResetToDefault();
            Assert.AreEqual(1.00f, service.DragSensitivity, 0.0001f);
            Assert.AreEqual(2, changeCount);
        }

        // --- Fixed-Offset Follow Responsiveness, Drag Threshold & Lift Duration ---

        [Test]
        public void ComputePointerDragTargetPosition_PreservesOriginalTouchOffset()
        {
            Vector3 pointerWorld = new Vector3(1.25f, 0f, 3.5f);
            Vector3 target = BlockController.ComputePointerDragTargetPosition(pointerWorld);

            Assert.AreEqual(pointerWorld.x, target.x, 0.0001f);
            Assert.AreEqual(BlockController.DragHeightY, target.y, 0.0001f);
            Assert.AreEqual(pointerWorld.z + BlockController.DragLiftOffsetZ, target.z, 0.0001f);
        }

        [Test]
        public void StepDragFollowPosition_HigherSensitivityTracksFaster_MaxIsInstant_AndAllConvergeToExactTarget()
        {
            Vector3 start = new Vector3(0f, 1f, -1f);
            Vector3 target = BlockController.ComputePointerDragTargetPosition(new Vector3(3f, 0f, 5f));
            float frameDt = 1f / 60f;

            Vector3 slowStep = BlockController.StepDragFollowPosition(start, target, 0.75f, frameDt);
            Vector3 normalStep = BlockController.StepDragFollowPosition(start, target, 1.00f, frameDt);
            Vector3 fastStep = BlockController.StepDragFollowPosition(start, target, 1.50f, frameDt);
            Vector3 instantStep = BlockController.StepDragFollowPosition(start, target, 1.75f, frameDt);

            Assert.Greater(normalStep.x, slowStep.x);
            Assert.Greater(fastStep.x, normalStep.x);
            Assert.Greater(instantStep.x, fastStep.x);
            Assert.AreEqual(target.x, instantStep.x, 0.0001f);
            Assert.AreEqual(target.y, instantStep.y, 0.0001f);
            Assert.AreEqual(target.z, instantStep.z, 0.0001f);

            // Even at slowest sensitivity, stepping over time settles to the exact original offset (no drift)
            Vector3 settled = start;
            for (int i = 0; i < 60; i++)
            {
                settled = BlockController.StepDragFollowPosition(settled, target, 0.75f, frameDt);
            }

            Assert.AreEqual(target.x, settled.x, 0.001f);
            Assert.AreEqual(target.y, settled.y, 0.001f);
            Assert.AreEqual(target.z, settled.z, 0.001f);
        }

        [Test]
        public void ComputePixelDragThreshold_MapsDefaultToTen_LowHigher_AndHighLower()
        {
            Assert.AreEqual(DragSettingsService.LowSensitivityDragThresholdPx, DragSettingsService.ComputePixelDragThreshold(0.75f));
            Assert.AreEqual(DragSettingsService.DefaultDragThresholdPx, DragSettingsService.ComputePixelDragThreshold(1.00f));
            Assert.AreEqual(DragSettingsService.HighSensitivityDragThresholdPx, DragSettingsService.ComputePixelDragThreshold(1.75f));
            Assert.Less(DragSettingsService.ComputePixelDragThreshold(1.50f), DragSettingsService.DefaultDragThresholdPx);
        }

        [Test]
        public void ComputeEffectiveLiftDuration_ScalesInverselyWithSensitivity()
        {
            float baseDuration = 0.20f;
            float slowDuration = DragSettingsService.ComputeEffectiveLiftDuration(baseDuration, 0.75f);
            float defaultDuration = DragSettingsService.ComputeEffectiveLiftDuration(baseDuration, 1.00f);
            float fastDuration = DragSettingsService.ComputeEffectiveLiftDuration(baseDuration, 1.75f);

            Assert.AreEqual(baseDuration, defaultDuration, 0.0001f);
            Assert.Greater(slowDuration, defaultDuration);
            Assert.Less(fastDuration, defaultDuration);
            Assert.GreaterOrEqual(fastDuration, DragSettingsService.MinEffectiveLiftDuration);
        }

        // --- Lobby Settings Integration ---

        [Test]
        public void LobbyController_DragSettings_SyncsUpdatesResetsAndFlushesOnClose()
        {
            var store = new FakeKeyValueStore();
            var dragService = new DragSettingsService(store);
            dragService.SetDragSensitivity(1.50f);
            dragService.Flush();
            int baselineSaves = store.SaveCallCount;

            var controllerGo = Track(new GameObject("TestLobbyController"));
            var customGo = Track(new GameObject("CustomOverlay", typeof(CanvasGroup)));
            var gameCenterGo = Track(new GameObject("GameCenterPanel", typeof(CanvasGroup)));
            var settingsGo = Track(new GameObject("SettingsOverlay", typeof(CanvasGroup)));

            var customView = customGo.AddComponent<LobbyWorldCustomizationOverlayView>();
            var gameCenterView = gameCenterGo.AddComponent<LobbyGameCenterPanelView>();
            var settingsView = settingsGo.AddComponent<LobbySettingsOverlayView>();

            var sliderGo = Track(new GameObject("DragSlider", typeof(Slider)));
            var valueTextGo = Track(new GameObject("DragValue", typeof(TextMeshProUGUI)));
            var resetBtnGo = Track(new GameObject("DragReset", typeof(Button)));

            var slider = sliderGo.GetComponent<Slider>();
            var valueText = valueTextGo.GetComponent<TextMeshProUGUI>();
            var resetBtn = resetBtnGo.GetComponent<Button>();
            settingsView.SetDragControlsForTest(slider, valueText, resetBtn);

            var router = controllerGo.AddComponent<LobbyUiRouterView>();
            router.SetReferencesForTest(customView, gameCenterView, settingsView);

            var controller = controllerGo.AddComponent<LobbyController>();
            controller.UiRouter = router;
            controller.SetDragSettingsServiceForTest(dragService);

            var onDisable = typeof(LobbyController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var onEnable = typeof(LobbyController).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            onDisable?.Invoke(controller, null);
            onEnable?.Invoke(controller, null);

            // Initial sync must reflect 1.50x without marking dirty
            Assert.AreEqual(0.75f, slider.value, 0.001f);
            Assert.AreEqual("1.50x", valueText.text);
            Assert.IsFalse(dragService.IsDirty);

            // Drag slider to 0.50 normalized -> 1.25x
            slider.value = 0.5f;
            Assert.AreEqual(1.25f, dragService.DragSensitivity, 0.0001f);
            Assert.AreEqual("1.25x", valueText.text);
            Assert.IsTrue(dragService.IsDirty);

            // Reset button returns to 1.00x
            resetBtn.onClick.Invoke();
            Assert.AreEqual(1.00f, dragService.DragSensitivity, 0.0001f);
            Assert.AreEqual(0.25f, slider.value, 0.001f);
            Assert.AreEqual("1.00x", valueText.text);

            // Closing overlay flushes store
            controller.CloseActiveLobbyUi();
            Assert.AreEqual(baselineSaves + 1, store.SaveCallCount);
            Assert.IsFalse(dragService.IsDirty);
        }

        // --- Pause Panel Integration ---

        [Test]
        public void PausePanelController_DragSettings_SyncsOnPauseUpdatesResetsAndFlushesOnContinue()
        {
            var store = new FakeKeyValueStore();
            var dragService = new DragSettingsService(store);
            dragService.SetDragSensitivity(1.50f);
            dragService.Flush();
            int baselineSaves = store.SaveCallCount;

            var holderGo = Track(new GameObject("PauseHolder"));
            var overlayGo = Track(new GameObject("PauseOverlayRoot"));
            overlayGo.SetActive(false);

            var continueBtn = Track(new GameObject("Continue", typeof(Button))).GetComponent<Button>();
            var restartBtn = Track(new GameObject("Restart", typeof(Button))).GetComponent<Button>();
            var homeBtn = Track(new GameObject("Home", typeof(Button))).GetComponent<Button>();
            var slider = Track(new GameObject("DragSlider", typeof(Slider))).GetComponent<Slider>();
            var valueText = Track(new GameObject("DragValue", typeof(TextMeshProUGUI))).GetComponent<TextMeshProUGUI>();
            var resetBtn = Track(new GameObject("DragReset", typeof(Button))).GetComponent<Button>();

            var view = holderGo.AddComponent<PausePanelView>();
            view.ConfigureForTest(overlayGo, continueBtn, restartBtn, homeBtn);
            view.ConfigureDragControlsForTest(slider, valueText, resetBtn);

            var flowService = new FakeGameFlowStateService { CurrentState = GameFlowStateId.Playing };
            var controller = holderGo.AddComponent<PausePanelController>();
            controller.SetDragSettingsServiceForTest(dragService);
            controller.InitializeForTest(view, null, flowService);

            // Enter Paused -> slider & label sync to 1.50x
            controller.Synchronize(GameFlowStateId.Paused);
            Assert.AreEqual(0.75f, slider.value, 0.001f);
            Assert.AreEqual("1.50x", valueText.text);
            Assert.IsTrue(slider.interactable);
            Assert.IsTrue(resetBtn.interactable);

            // Adjust sensitivity in Pause -> 1.25x
            slider.value = 0.50f;
            Assert.AreEqual(1.25f, dragService.DragSensitivity, 0.0001f);
            Assert.AreEqual("1.25x", valueText.text);

            // Reset button -> 1.00x
            resetBtn.onClick.Invoke();
            Assert.AreEqual(1.00f, dragService.DragSensitivity, 0.0001f);
            Assert.AreEqual("1.00x", valueText.text);

            // Continue flushes dirty settings
            controller.HandleContinueRequested();
            Assert.AreEqual(baselineSaves + 1, store.SaveCallCount);
            Assert.IsFalse(dragService.IsDirty);

            // Non-interactable state disables drag controls too
            view.SetActionsInteractable(false);
            Assert.IsFalse(slider.interactable);
            Assert.IsFalse(resetBtn.interactable);
        }
    }
}
