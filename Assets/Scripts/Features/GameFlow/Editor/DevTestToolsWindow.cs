#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading;
using BlockBlast.Features.Feedback.DebugTools;
using BlockBlast.Features.Lobby.WorldCustomization;
using BlockBlast.Features.WorldCustomization;
using UnityEditor;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.EditorSupport
{
    /// <summary>
    /// Unified Unity Editor-only testing window combining World switching/unlock bypass,
    /// Feedback (Haptics/CameraShake) quick testing, and Tray Theme Rotation animation testing.
    /// Zero runtime UI or build footprint.
    /// </summary>
    public sealed class DevTestToolsWindow : EditorWindow
    {
        private const string DefaultFeedbackCatalogPath = "Assets/ScriptableObjects/Feedback/Debug/FeedbackQuickTestCatalog.asset";
        private static readonly string[] PositionLabels = { "Left", "Center", "Right" };

        private Vector2 _scrollPosition;
        private bool _foldoutWorlds = true;
        private bool _foldoutFeedback = true;
        private bool _foldoutTheme = true;

        private WorldCatalogSO _worldCatalog;
        private FeedbackQuickTestCatalogSO _feedbackCatalog;
        private FeedbackQuickTestSession _feedbackSession;
        private ThemeTransitionSO _themeTransitionAsset;
        private TrayThemeTransitionAnimationSO _customAnimationOverride;

        private bool _isSwitchingWorld;
        private string _worldStatus = string.Empty;
        private MessageType _worldStatusType = MessageType.Info;
        private string _themeStatus = string.Empty;
        private MessageType _themeStatusType = MessageType.Info;

        [MenuItem("Tools/Block Blast/Dev Test Tools")]
        public static void OpenWindow()
        {
            DevTestToolsWindow window = GetWindow<DevTestToolsWindow>("Dev Test Tools");
            window.minSize = new Vector2(300f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            ResolveDefaultAssets();
            RebuildFeedbackSession();
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            _isSwitchingWorld = false;
            _worldStatus = string.Empty;
            _themeStatus = string.Empty;
            RebuildFeedbackSession();
            Repaint();
        }

        private void OnGUI()
        {
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            DrawHeaderStatus();
            EditorGUILayout.Space(4f);
            DrawWorldsSection();
            EditorGUILayout.Space(6f);
            DrawFeedbackSection();
            EditorGUILayout.Space(6f);
            DrawThemeRotationSection();

            EditorGUILayout.EndScrollView();
        }

        private static void DrawHeaderStatus()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Enter Play Mode to switch worlds, trigger feedback profiles, or test tray theme animations.",
                    MessageType.Info);
            }
        }

        private void DrawWorldsSection()
        {
            _foldoutWorlds = EditorGUILayout.BeginFoldoutHeaderGroup(_foldoutWorlds, "1. Worlds Test");
            if (_foldoutWorlds)
            {
                EditorGUI.indentLevel++;

                bool unlockAll = LobbyWorldCustomizationDataController.EditorDevUnlockBypassEnabled;
                bool updatedUnlockAll = EditorGUILayout.ToggleLeft("Unlock All Worlds (Editor Only)", unlockAll);
                if (updatedUnlockAll != unlockAll)
                {
                    LobbyWorldCustomizationDataController.SetEditorDevUnlockBypass(updatedUnlockAll);
                    _worldStatus = updatedUnlockAll
                        ? "Unlock All Worlds enabled (persisted in Editor PlayerPrefs)."
                        : "Unlock All Worlds disabled.";
                    _worldStatusType = MessageType.Info;
                }

                EditorGUILayout.Space(2f);
                _worldCatalog = (WorldCatalogSO)EditorGUILayout.ObjectField(
                    "World Catalog",
                    _worldCatalog,
                    typeof(WorldCatalogSO),
                    false);

                if (_worldCatalog == null)
                {
                    if (GUILayout.Button("Auto-Find WorldCatalogSO"))
                    {
                        _worldCatalog = FindFirstAsset<WorldCatalogSO>();
                    }
                }
                else
                {
                    IWorldService worldService = null;
                    bool hasWorldService = Application.isPlaying && ServiceLocator.TryGet(out worldService) && worldService != null;
                    string activeWorldId = hasWorldService ? worldService.SelectedWorldId : string.Empty;

                    EditorGUILayout.LabelField(
                        "Active World",
                        hasWorldService ? (string.IsNullOrEmpty(activeWorldId) ? "(none)" : activeWorldId) : "(Play Mode only)");

                    using (new EditorGUI.DisabledScope(!hasWorldService || _isSwitchingWorld))
                    {
                        IReadOnlyList<WorldDefinition> worlds = _worldCatalog.Worlds;
                        if (worlds != null && worlds.Count > 0)
                        {
                            DrawButtonGrid(worlds.Count, 2, i =>
                            {
                                WorldDefinition def = worlds[i];
                                if (def == null) return;
                                bool isCurrent = hasWorldService &&
                                                 string.Equals(def.Id, activeWorldId, StringComparison.OrdinalIgnoreCase);
                                string label = isCurrent
                                    ? $"[Active] {GetWorldLabel(def)}"
                                    : GetWorldLabel(def);

                                using (new EditorGUI.DisabledScope(isCurrent))
                                {
                                    if (GUILayout.Button(label, GUILayout.Height(24f)))
                                    {
                                        SwitchWorldAsync(worldService, def.Id);
                                    }
                                }
                            });
                        }
                    }
                }

                if (!string.IsNullOrEmpty(_worldStatus))
                {
                    EditorGUILayout.HelpBox(_worldStatus, _worldStatusType);
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawFeedbackSection()
        {
            _foldoutFeedback = EditorGUILayout.BeginFoldoutHeaderGroup(_foldoutFeedback, "2. Feedback Quick Test (FB)");
            if (_foldoutFeedback)
            {
                EditorGUI.indentLevel++;

                EditorGUI.BeginChangeCheck();
                _feedbackCatalog = (FeedbackQuickTestCatalogSO)EditorGUILayout.ObjectField(
                    "Catalog",
                    _feedbackCatalog,
                    typeof(FeedbackQuickTestCatalogSO),
                    false);
                if (EditorGUI.EndChangeCheck())
                {
                    RebuildFeedbackSession();
                }

                if (_feedbackCatalog == null)
                {
                    if (GUILayout.Button("Auto-Find FeedbackQuickTestCatalogSO"))
                    {
                        _feedbackCatalog = FindFeedbackCatalog();
                        RebuildFeedbackSession();
                    }
                }
                else
                {
                    EnsureFeedbackSession();

                    int currentPreset = (int)_feedbackSession.PositionPreset;
                    int nextPreset = GUILayout.Toolbar(currentPreset, PositionLabels);
                    if (nextPreset != currentPreset)
                    {
                        _feedbackSession.SetPositionPreset((FeedbackQuickTestPositionPreset)nextPreset);
                    }

                    bool ignoreCooldown = EditorGUILayout.ToggleLeft("Ignore Cooldown", _feedbackSession.IgnoreCooldown);
                    if (ignoreCooldown != _feedbackSession.IgnoreCooldown)
                    {
                        _feedbackSession.SetIgnoreCooldown(ignoreCooldown);
                    }

                    IReadOnlyList<FeedbackQuickTestEntry> entries = _feedbackCatalog.Entries;
                    using (new EditorGUI.DisabledScope(!Application.isPlaying))
                    {
                        if (entries != null && entries.Count > 0)
                        {
                            DrawButtonGrid(entries.Count, 2, i =>
                            {
                                FeedbackQuickTestEntry entry = entries[i];
                                string label = entry != null ? entry.DisplayName : $"Entry {i}";
                                if (GUILayout.Button(label, GUILayout.Height(24f)))
                                {
                                    _feedbackSession.SetTapToPlay(true);
                                    _feedbackSession.SelectProfile(i);
                                }
                            });
                        }
                        else
                        {
                            EditorGUILayout.HelpBox("Catalog has no FeedbackProfileSO entries.", MessageType.Warning);
                        }
                    }

                    FeedbackQuickTestStatus status = _feedbackSession.GetStatus();
                    string hapticInfo = status.HasHapticService
                        ? (status.HapticEnabled ? "ON" : "OFF")
                        : "Missing";
                    string shakeInfo = status.HasCameraShakeService
                        ? (status.ShakeEnabled ? "ON" : "OFF")
                        : "Missing";
                    EditorGUILayout.HelpBox(
                        $"Haptic: {hapticInfo} | Shake: {shakeInfo}\nLast: {status.LastActionSummary}",
                        MessageType.None);
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawThemeRotationSection()
        {
            _foldoutTheme = EditorGUILayout.BeginFoldoutHeaderGroup(_foldoutTheme, "3. Tray Theme Rotation Test");
            if (_foldoutTheme)
            {
                EditorGUI.indentLevel++;

                _themeTransitionAsset = (ThemeTransitionSO)EditorGUILayout.ObjectField(
                    "Transition Asset",
                    _themeTransitionAsset,
                    typeof(ThemeTransitionSO),
                    false);

                ThemeRotationController controller = FindLiveThemeRotationController();
                IBlockService blockService = null;
                bool hasPlayServices = Application.isPlaying &&
                                       controller != null &&
                                       ServiceLocator.TryGet(out blockService) &&
                                       blockService != null;

                string currentThemeLabel = hasPlayServices && blockService.CurrentBlockType != null
                    ? blockService.CurrentBlockType.typeId
                    : "(Enter PlayScene)";
                EditorGUILayout.LabelField("Current Block Theme", currentThemeLabel);

                using (new EditorGUI.DisabledScope(!hasPlayServices))
                {
                    if (GUILayout.Button("Test Next Theme (Configured Transition)", GUILayout.Height(26f)))
                    {
                        TriggerThemeTest(null, _themeTransitionAsset);
                    }

                    List<TrayThemeTransitionAnimationSO> animations = CollectAvailableAnimations(_themeTransitionAsset, controller);
                    if (animations.Count > 0)
                    {
                        EditorGUILayout.LabelField("Test Specific Animation", EditorStyles.miniBoldLabel);
                        DrawButtonGrid(animations.Count, 2, i =>
                        {
                            TrayThemeTransitionAnimationSO anim = animations[i];
                            if (GUILayout.Button(anim.name, GUILayout.Height(24f)))
                            {
                                TriggerThemeTest(anim, _themeTransitionAsset);
                            }
                        });
                    }

                    EditorGUILayout.Space(2f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        _customAnimationOverride = (TrayThemeTransitionAnimationSO)EditorGUILayout.ObjectField(
                            "Custom Anim",
                            _customAnimationOverride,
                            typeof(TrayThemeTransitionAnimationSO),
                            false);

                        using (new EditorGUI.DisabledScope(_customAnimationOverride == null))
                        {
                            if (GUILayout.Button("Test", GUILayout.Width(54f)))
                            {
                                TriggerThemeTest(_customAnimationOverride, _themeTransitionAsset);
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(_themeStatus))
                {
                    EditorGUILayout.HelpBox(_themeStatus, _themeStatusType);
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void TriggerThemeTest(
            TrayThemeTransitionAnimationSO animationOverride,
            ThemeTransitionSO transitionOverride)
        {
            bool ok = TryTriggerTrayThemeTest(animationOverride, transitionOverride, out string status);
            _themeStatus = status;
            _themeStatusType = ok ? MessageType.Info : MessageType.Warning;
            Repaint();
        }

        public static bool TryTriggerTrayThemeTest(
            TrayThemeTransitionAnimationSO animationOverride,
            ThemeTransitionSO transitionOverride,
            out string statusMessage)
        {
            if (!Application.isPlaying)
            {
                statusMessage = "Enter Play Mode and open PlayScene to test tray theme animations.";
                return false;
            }

            ThemeRotationController controller = FindLiveThemeRotationController();
            if (controller == null)
            {
                statusMessage = "No active ThemeRotationController found. Navigate to PlayScene first.";
                return false;
            }

            ThemeTransitionSO resolvedTransition = transitionOverride;
            if (resolvedTransition == null && (controller.Profile == null || controller.Profile.transition == null))
            {
                resolvedTransition = FindFirstAsset<ThemeTransitionSO>();
            }

            return controller.EditorTriggerThemeRotation(animationOverride, resolvedTransition, out statusMessage);
        }

        private async void SwitchWorldAsync(IWorldService worldService, string worldId)
        {
            if (worldService == null || string.IsNullOrWhiteSpace(worldId)) return;

            _isSwitchingWorld = true;
            _worldStatus = $"Switching world to '{worldId}'...";
            _worldStatusType = MessageType.Info;
            Repaint();

            try
            {
                WorldChangeResult result = await worldService.ChangeWorldAsync(worldId, CancellationToken.None);
                _worldStatus = result.IsSuccess
                    ? $"Switched world to '{worldId}'."
                    : $"Failed to switch to '{worldId}': {result.ErrorMessage}";
                _worldStatusType = result.IsSuccess ? MessageType.Info : MessageType.Warning;
            }
            catch (Exception ex)
            {
                _worldStatus = $"Error switching world: {ex.Message}";
                _worldStatusType = MessageType.Error;
            }
            finally
            {
                _isSwitchingWorld = false;
                Repaint();
            }
        }

        private void ResolveDefaultAssets()
        {
            if (_worldCatalog == null) _worldCatalog = FindFirstAsset<WorldCatalogSO>();
            if (_feedbackCatalog == null) _feedbackCatalog = FindFeedbackCatalog();
            if (_themeTransitionAsset == null) _themeTransitionAsset = FindFirstAsset<ThemeTransitionSO>();
        }

        private void EnsureFeedbackSession()
        {
            if (_feedbackSession == null)
            {
                RebuildFeedbackSession();
            }
        }

        private void RebuildFeedbackSession()
        {
            _feedbackSession = new FeedbackQuickTestSession(_feedbackCatalog);
            _feedbackSession.SetTapToPlay(true);
            _feedbackSession.SetIgnoreCooldown(true);
        }

        private static ThemeRotationController FindLiveThemeRotationController()
        {
            if (!Application.isPlaying) return null;

            if (ServiceLocator.TryGet<IThemeRotationService>(out var service) &&
                service is ThemeRotationController controller &&
                controller != null)
            {
                return controller;
            }

            return UnityEngine.Object.FindAnyObjectByType<ThemeRotationController>();
        }

        private static List<TrayThemeTransitionAnimationSO> CollectAvailableAnimations(
            ThemeTransitionSO transitionAsset,
            ThemeRotationController controller)
        {
            var result = new List<TrayThemeTransitionAnimationSO>();
            ThemeTransitionSO source = transitionAsset != null
                ? transitionAsset
                : (controller != null && controller.Profile != null ? controller.Profile.transition : null);

            if (source != null)
            {
                AddUnique(result, source.primaryAnimation);
                if (source.animationPool != null)
                {
                    for (int i = 0; i < source.animationPool.Length; i++)
                    {
                        AddUnique(result, source.animationPool[i]);
                    }
                }
            }

            if (result.Count == 0)
            {
                string[] guids = AssetDatabase.FindAssets("t:TrayThemeTransitionAnimationSO");
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    AddUnique(result, AssetDatabase.LoadAssetAtPath<TrayThemeTransitionAnimationSO>(path));
                }
            }

            return result;
        }

        private static void AddUnique(List<TrayThemeTransitionAnimationSO> list, TrayThemeTransitionAnimationSO item)
        {
            if (item != null && !list.Contains(item))
            {
                list.Add(item);
            }
        }

        private static FeedbackQuickTestCatalogSO FindFeedbackCatalog()
        {
            var exact = AssetDatabase.LoadAssetAtPath<FeedbackQuickTestCatalogSO>(DefaultFeedbackCatalogPath);
            return exact != null ? exact : FindFirstAsset<FeedbackQuickTestCatalogSO>();
        }

        private static T FindFirstAsset<T>() where T : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids == null || guids.Length == 0) return null;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static string GetWorldLabel(WorldDefinition def)
        {
            return !string.IsNullOrWhiteSpace(def.DisplayName) ? def.DisplayName : def.Id;
        }

        private static void DrawButtonGrid(int count, int columns, Action<int> drawItem)
        {
            int safeColumns = Mathf.Max(1, columns);
            for (int rowStart = 0; rowStart < count; rowStart += safeColumns)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int col = 0; col < safeColumns; col++)
                    {
                        int index = rowStart + col;
                        if (index < count)
                        {
                            drawItem(index);
                        }
                        else
                        {
                            GUILayout.FlexibleSpace();
                        }
                    }
                }
            }
        }
    }
}
#endif
