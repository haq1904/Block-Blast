#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.EditorSupport
{
    /// <summary>
    /// Adds an Editor-only PlayMode test button to every TrayThemeTransitionAnimationSO Inspector
    /// so animation timing/curves can be previewed on the active tray with one click.
    /// </summary>
    [CustomEditor(typeof(TrayThemeTransitionAnimationSO), true)]
    public sealed class TrayThemeTransitionAnimationEditor : Editor
    {
        private string _lastStatus;
        private MessageType _lastStatusType = MessageType.Info;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Editor PlayMode Test", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                {
                    if (GUILayout.Button("Test This Animation on Tray (PlayMode)", GUILayout.Height(28f)))
                    {
                        var anim = (TrayThemeTransitionAnimationSO)target;
                        bool ok = DevTestToolsWindow.TryTriggerTrayThemeTest(anim, null, out _lastStatus);
                        _lastStatusType = ok ? MessageType.Info : MessageType.Warning;
                    }
                }

                if (GUILayout.Button("Open Dev Test Tools Window"))
                {
                    DevTestToolsWindow.OpenWindow();
                }

                if (!Application.isPlaying)
                {
                    EditorGUILayout.HelpBox(
                        "Enter Play Mode and navigate to PlayScene to preview this animation on the tray.",
                        MessageType.None);
                }
                else if (!string.IsNullOrEmpty(_lastStatus))
                {
                    EditorGUILayout.HelpBox(_lastStatus, _lastStatusType);
                }
            }
        }
    }

    /// <summary>
    /// Adds Editor-only PlayMode test controls to ThemeTransitionSO Inspector
    /// to test either the configured strategy or individual animations in animationPool.
    /// </summary>
    [CustomEditor(typeof(ThemeTransitionSO))]
    public sealed class ThemeTransitionEditor : Editor
    {
        private string _lastStatus;
        private MessageType _lastStatusType = MessageType.Info;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var transition = (ThemeTransitionSO)target;

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Editor PlayMode Test", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                {
                    if (GUILayout.Button("Test Configured Transition on Tray", GUILayout.Height(28f)))
                    {
                        bool ok = DevTestToolsWindow.TryTriggerTrayThemeTest(null, transition, out _lastStatus);
                        _lastStatusType = ok ? MessageType.Info : MessageType.Warning;
                    }

                    if (transition.animationPool != null && transition.animationPool.Length > 0)
                    {
                        EditorGUILayout.Space(4f);
                        EditorGUILayout.LabelField("Test Pool Entry", EditorStyles.miniBoldLabel);
                        for (int i = 0; i < transition.animationPool.Length; i++)
                        {
                            TrayThemeTransitionAnimationSO entry = transition.animationPool[i];
                            if (entry == null) continue;

                            if (GUILayout.Button($"Test: {entry.name}", GUILayout.Height(22f)))
                            {
                                bool ok = DevTestToolsWindow.TryTriggerTrayThemeTest(entry, transition, out _lastStatus);
                                _lastStatusType = ok ? MessageType.Info : MessageType.Warning;
                            }
                        }
                    }
                }

                if (GUILayout.Button("Open Dev Test Tools Window"))
                {
                    DevTestToolsWindow.OpenWindow();
                }

                if (!Application.isPlaying)
                {
                    EditorGUILayout.HelpBox(
                        "Enter Play Mode and navigate to PlayScene to preview theme transitions on the tray.",
                        MessageType.None);
                }
                else if (!string.IsNullOrEmpty(_lastStatus))
                {
                    EditorGUILayout.HelpBox(_lastStatus, _lastStatusType);
                }
            }
        }
    }
}
#endif
