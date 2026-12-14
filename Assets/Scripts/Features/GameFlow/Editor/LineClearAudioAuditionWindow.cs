#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using BlockBlast.Features.Feedback.Audio;
using UnityEditor;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.EditorSupport
{
    /// <summary>
    /// Editor-only utility window for auditioning all Line Clear escalation audio packs
    /// (individual tiers 1..8, All Clear, or sequential 1 -> 8 playback) and switching the
    /// active pack in one click without entering Play Mode.
    /// </summary>
    public sealed class LineClearAudioAuditionWindow : EditorWindow
    {
        private const string DefaultConfigAssetPath = "Assets/ScriptableObjects/Audio/LineClearEscalation/LineClearAudioEscalationConfig.asset";

        private static MethodInfo s_playPreviewClipMethod;
        private static MethodInfo s_stopAllPreviewClipsMethod;
        private static bool s_audioUtilResolved;

        private Vector2 _scrollPosition;
        private LineClearAudioEscalationConfigSO _escalationConfig;
        private readonly List<LineClearAudioPackSO> _packs = new List<LineClearAudioPackSO>();
        private float _sequenceIntervalSeconds = 0.36f;

        private LineClearAudioPackSO _sequencePack;
        private int _sequenceIndex = -1;
        private double _nextSequenceStepTime;
        private bool _sequenceIncludeAllClear = true;
        private string _statusMessage = string.Empty;

        [MenuItem("Tools/Block Blast/Line Clear Audio Audition")]
        public static void OpenWindow()
        {
            LineClearAudioAuditionWindow window = GetWindow<LineClearAudioAuditionWindow>("Line Clear Audio");
            window.minSize = new Vector2(360f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshAssets();
            EditorApplication.update -= TickSequencePreview;
            EditorApplication.update += TickSequencePreview;
        }

        private void OnDisable()
        {
            StopSequencePreview();
            EditorApplication.update -= TickSequencePreview;
        }

        private void OnGUI()
        {
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            EditorGUILayout.LabelField("Line Clear Escalation Audio Audition", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Audition all generated packs right in Edit Mode or Play Mode. Click 'Use Active' to switch the live pack immediately.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                _escalationConfig = (LineClearAudioEscalationConfigSO)EditorGUILayout.ObjectField(
                    "Escalation Config",
                    _escalationConfig,
                    typeof(LineClearAudioEscalationConfigSO),
                    false);

                if (GUILayout.Button("Refresh", GUILayout.Width(68f)))
                {
                    RefreshAssets();
                }
            }

            if (_escalationConfig != null)
            {
                LineClearAudioPackSelectionMode currentMode = _escalationConfig.SelectionMode;
                int modeIndex = currentMode == LineClearAudioPackSelectionMode.RandomPerSession ? 0 : 1;
                int nextModeIndex = GUILayout.Toolbar(modeIndex, new[] { "Random Per Session (4 Packs)", "Fixed Pack" });
                if (nextModeIndex != modeIndex)
                {
                    SetSelectionMode(nextModeIndex == 0
                        ? LineClearAudioPackSelectionMode.RandomPerSession
                        : LineClearAudioPackSelectionMode.Fixed);
                }
            }

            _sequenceIntervalSeconds = EditorGUILayout.Slider("Sequence Step (s)", _sequenceIntervalSeconds, 0.18f, 0.75f);
            _sequenceIncludeAllClear = EditorGUILayout.ToggleLeft("Include All Clear clip at end of sequence", _sequenceIncludeAllClear);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_sequencePack == null))
                {
                    if (GUILayout.Button("Stop Sequence", GUILayout.Height(22f)))
                    {
                        StopSequencePreview();
                    }
                }
            }

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.HelpBox(_statusMessage, MessageType.None);
            }

            EditorGUILayout.Space(6f);

            if (_packs.Count == 0)
            {
                EditorGUILayout.HelpBox("No LineClearAudioPackSO assets found in project.", MessageType.Warning);
            }
            else
            {
                for (int i = 0; i < _packs.Count; i++)
                {
                    DrawPackCard(_packs[i]);
                    EditorGUILayout.Space(6f);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawPackCard(LineClearAudioPackSO pack)
        {
            if (pack == null)
            {
                return;
            }

            bool isFixedMode = _escalationConfig != null && _escalationConfig.SelectionMode == LineClearAudioPackSelectionMode.Fixed;
            bool isPinned = isFixedMode && _escalationConfig.ActivePack == pack;
            bool isInPool = IsPackInPool(pack);
            bool isSequencing = _sequencePack == pack;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string prefix = isPinned ? "[FIXED] " : (!isFixedMode && isInPool ? "[POOL] " : string.Empty);
                    EditorGUILayout.LabelField(prefix + pack.DisplayName, EditorStyles.boldLabel);

                    if (GUILayout.Button("Ping", GUILayout.Width(48f)))
                    {
                        EditorGUIUtility.PingObject(pack);
                    }

                    using (new EditorGUI.DisabledScope(_escalationConfig == null || isPinned))
                    {
                        if (GUILayout.Button(isPinned ? "Pinned" : "Pin Fixed", GUILayout.Width(76f)))
                        {
                            SetActivePack(pack);
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(isSequencing ? "Restart 1 -> 8" : "Play 1 -> 8", GUILayout.Height(24f)))
                    {
                        StartSequencePreview(pack);
                    }
                }

                AudioClip[] clips = pack.EscalationClips;
                int count = clips != null ? clips.Length : 0;
                if (count > 0)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int i = 0; i < count; i++)
                        {
                            AudioClip tierClip = clips[i];
                            using (new EditorGUI.DisabledScope(tierClip == null))
                            {
                                bool isCurrentStep = isSequencing && _sequenceIndex == i;
                                string label = isCurrentStep ? $"[{i + 1}]" : (i + 1).ToString();
                                if (GUILayout.Button(label, GUILayout.Height(22f)))
                                {
                                    StopSequencePreview();
                                    PlayClipPreview(tierClip, pack.Volume);
                                    _statusMessage = $"Playing {pack.DisplayName} — Tier {i + 1}";
                                }
                            }
                        }

                        using (new EditorGUI.DisabledScope(pack.AllClearClip == null))
                        {
                            if (GUILayout.Button("All", GUILayout.Width(38f), GUILayout.Height(22f)))
                            {
                                StopSequencePreview();
                                PlayClipPreview(pack.AllClearClip, pack.Volume);
                                _statusMessage = $"Playing {pack.DisplayName} — All Clear";
                            }
                        }
                    }
                }
            }
        }

        private void RefreshAssets()
        {
            if (_escalationConfig == null)
            {
                _escalationConfig = AssetDatabase.LoadAssetAtPath<LineClearAudioEscalationConfigSO>(DefaultConfigAssetPath);
                if (_escalationConfig == null)
                {
                    string[] cfgGuids = AssetDatabase.FindAssets("t:LineClearAudioEscalationConfigSO");
                    if (cfgGuids != null && cfgGuids.Length > 0)
                    {
                        _escalationConfig = AssetDatabase.LoadAssetAtPath<LineClearAudioEscalationConfigSO>(
                            AssetDatabase.GUIDToAssetPath(cfgGuids[0]));
                    }
                }
            }

            _packs.Clear();
            string[] packGuids = AssetDatabase.FindAssets("t:LineClearAudioPackSO");
            if (packGuids != null)
            {
                for (int i = 0; i < packGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(packGuids[i]);
                    LineClearAudioPackSO pack = AssetDatabase.LoadAssetAtPath<LineClearAudioPackSO>(path);
                    if (pack != null)
                    {
                        _packs.Add(pack);
                    }
                }
            }

            _packs.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsPackInPool(LineClearAudioPackSO pack)
        {
            if (_escalationConfig == null || pack == null || _escalationConfig.PackPool == null)
            {
                return false;
            }

            LineClearAudioPackSO[] pool = _escalationConfig.PackPool;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == pack)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetSelectionMode(LineClearAudioPackSelectionMode mode)
        {
            if (_escalationConfig == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(_escalationConfig);
            SerializedProperty modeProp = so.FindProperty("_selectionMode");
            if (modeProp != null)
            {
                modeProp.enumValueIndex = (int)mode;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(_escalationConfig);
                AssetDatabase.SaveAssets();
                _statusMessage = mode == LineClearAudioPackSelectionMode.RandomPerSession
                    ? "Mode set to Random Per Session (picks 1 of 4 packs per game without back-to-back repeats)."
                    : $"Mode set to Fixed ({(_escalationConfig.ActivePack != null ? _escalationConfig.ActivePack.DisplayName : "None")}).";
                Repaint();
            }
        }

        private void SetActivePack(LineClearAudioPackSO pack)
        {
            if (_escalationConfig == null || pack == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(_escalationConfig);
            SerializedProperty prop = so.FindProperty("_activePack");
            SerializedProperty modeProp = so.FindProperty("_selectionMode");
            if (prop != null)
            {
                prop.objectReferenceValue = pack;
                if (modeProp != null)
                {
                    modeProp.enumValueIndex = (int)LineClearAudioPackSelectionMode.Fixed;
                }
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(_escalationConfig);
                AssetDatabase.SaveAssets();
                _statusMessage = $"Pinned Fixed pack to '{pack.DisplayName}'.";
                Repaint();
            }
        }

        private void StartSequencePreview(LineClearAudioPackSO pack)
        {
            if (pack == null || !pack.HasPlayableClip)
            {
                return;
            }

            _sequencePack = pack;
            _sequenceIndex = -1;
            _nextSequenceStepTime = EditorApplication.timeSinceStartup;
            _statusMessage = $"Playing sequence: {pack.DisplayName}...";
            Repaint();
        }

        private void StopSequencePreview()
        {
            _sequencePack = null;
            _sequenceIndex = -1;
            StopAllPreviewClips();
            Repaint();
        }

        private void TickSequencePreview()
        {
            if (_sequencePack == null)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now < _nextSequenceStepTime)
            {
                return;
            }

            AudioClip[] clips = _sequencePack.EscalationClips;
            int tierCount = clips != null ? clips.Length : 0;
            _sequenceIndex++;

            if (_sequenceIndex < tierCount)
            {
                AudioClip nextClip = clips[_sequenceIndex];
                if (nextClip != null)
                {
                    PlayClipPreview(nextClip, _sequencePack.Volume);
                }

                _statusMessage = $"Playing {_sequencePack.DisplayName} — Tier {_sequenceIndex + 1}/{tierCount}";
                _nextSequenceStepTime = now + _sequenceIntervalSeconds;
                Repaint();
                return;
            }

            if (_sequenceIncludeAllClear && _sequenceIndex == tierCount && _sequencePack.AllClearClip != null)
            {
                PlayClipPreview(_sequencePack.AllClearClip, _sequencePack.Volume);
                _statusMessage = $"Playing {_sequencePack.DisplayName} — All Clear";
                _nextSequenceStepTime = now + _sequenceIntervalSeconds * 1.4f;
                Repaint();
                return;
            }

            _sequencePack = null;
            _sequenceIndex = -1;
            _statusMessage = "Sequence preview complete.";
            Repaint();
        }

        internal static void PlayClipPreview(AudioClip clip, float volume = 1f)
        {
            if (clip == null)
            {
                return;
            }

            if (Application.isPlaying && ServiceLocator.TryGet<ISoundFXService>(out var sfx) && sfx != null)
            {
                sfx.PlaySound(clip, volume);
                return;
            }

            EnsureAudioUtilMethods();
            if (s_playPreviewClipMethod != null)
            {
                ParameterInfo[] parameters = s_playPreviewClipMethod.GetParameters();
                if (parameters.Length == 3)
                {
                    s_playPreviewClipMethod.Invoke(null, new object[] { clip, 0, false });
                }
                else if (parameters.Length == 1)
                {
                    s_playPreviewClipMethod.Invoke(null, new object[] { clip });
                }
            }
        }

        internal static void StopAllPreviewClips()
        {
            EnsureAudioUtilMethods();
            s_stopAllPreviewClipsMethod?.Invoke(null, null);
        }

        private static void EnsureAudioUtilMethods()
        {
            if (s_audioUtilResolved)
            {
                return;
            }

            s_audioUtilResolved = true;
            Assembly editorAssembly = typeof(AudioImporter).Assembly;
            Type audioUtilType = editorAssembly.GetType("UnityEditor.AudioUtil");
            if (audioUtilType == null)
            {
                return;
            }

            s_playPreviewClipMethod = audioUtilType.GetMethod(
                "PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) },
                null) ?? audioUtilType.GetMethod(
                "PlayClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip) },
                null);

            s_stopAllPreviewClipsMethod = audioUtilType.GetMethod(
                "StopAllPreviewClips",
                BindingFlags.Static | BindingFlags.Public) ?? audioUtilType.GetMethod(
                "StopAllClips",
                BindingFlags.Static | BindingFlags.Public);
        }
    }

    [CustomEditor(typeof(LineClearAudioPackSO))]
    public sealed class LineClearAudioPackInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            LineClearAudioPackSO pack = (LineClearAudioPackSO)target;
            if (pack == null)
            {
                return;
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Quick Audition", EditorStyles.boldLabel);

            AudioClip[] clips = pack.EscalationClips;
            if (clips != null && clips.Length > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        using (new EditorGUI.DisabledScope(clips[i] == null))
                        {
                            if (GUILayout.Button((i + 1).ToString(), GUILayout.Height(22f)))
                            {
                                LineClearAudioAuditionWindow.PlayClipPreview(clips[i], pack.Volume);
                            }
                        }
                    }

                    using (new EditorGUI.DisabledScope(pack.AllClearClip == null))
                    {
                        if (GUILayout.Button("All", GUILayout.Width(38f), GUILayout.Height(22f)))
                        {
                            LineClearAudioAuditionWindow.PlayClipPreview(pack.AllClearClip, pack.Volume);
                        }
                    }
                }
            }

            if (GUILayout.Button("Open Line Clear Audio Audition Window", GUILayout.Height(24f)))
            {
                LineClearAudioAuditionWindow.OpenWindow();
            }
        }
    }
}
#endif
