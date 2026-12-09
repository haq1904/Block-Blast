using System;
using System.Collections.Generic;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;

namespace BlockBlast.Features.Feedback.DebugTools
{
    [Serializable]
    public sealed class FeedbackQuickTestEntry
    {
        [Tooltip("Short button label displayed in the quick test drawer.")]
        [SerializeField] private string _displayName;

        [Tooltip("Feedback profile asset triggered when this entry is selected.")]
        [SerializeField] private FeedbackProfileSO _profile;

        public string DisplayName => !string.IsNullOrWhiteSpace(_displayName)
            ? _displayName
            : (_profile != null ? _profile.name : "Unnamed");

        public FeedbackProfileSO Profile => _profile;

        public FeedbackQuickTestEntry() { }

        public FeedbackQuickTestEntry(string displayName, FeedbackProfileSO profile)
        {
            _displayName = displayName;
            _profile = profile;
        }
    }

    /// <summary>
    /// Stateless catalog listing FeedbackProfileSO presets for the dev quick-test overlay.
    /// </summary>
    [CreateAssetMenu(fileName = "FeedbackQuickTestCatalog", menuName = "BlockBlast/Feedback/Quick Test Catalog")]
    public sealed class FeedbackQuickTestCatalogSO : ScriptableObject
    {
        [Header("Profiles")]
        [SerializeField] private List<FeedbackQuickTestEntry> _entries = new List<FeedbackQuickTestEntry>();

        [Header("Simulated World Positions")]
        [SerializeField] private Vector3 _centerPosition = new Vector3(0f, 0f, 5f);
        [SerializeField] private Vector3 _leftPosition = new Vector3(-3.5f, 0f, 5f);
        [SerializeField] private Vector3 _rightPosition = new Vector3(3.5f, 0f, 5f);

        public IReadOnlyList<FeedbackQuickTestEntry> Entries => _entries;

        public Vector3 GetWorldPosition(FeedbackQuickTestPositionPreset preset)
        {
            return preset switch
            {
                FeedbackQuickTestPositionPreset.Left => _leftPosition,
                FeedbackQuickTestPositionPreset.Right => _rightPosition,
                _ => _centerPosition
            };
        }

        public void ConfigureForTest(
            IEnumerable<FeedbackQuickTestEntry> entries,
            Vector3? centerPosition = null,
            Vector3? leftPosition = null,
            Vector3? rightPosition = null)
        {
            _entries = entries != null ? new List<FeedbackQuickTestEntry>(entries) : new List<FeedbackQuickTestEntry>();
            if (centerPosition.HasValue) _centerPosition = centerPosition.Value;
            if (leftPosition.HasValue) _leftPosition = leftPosition.Value;
            if (rightPosition.HasValue) _rightPosition = rightPosition.Value;
        }

#if UNITY_EDITOR
        [ContextMenu("Populate From Feedback Profiles Folder")]
        private void PopulateFromProfilesFolder()
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets(
                "t:FeedbackProfileSO",
                new[] { "Assets/ScriptableObjects/Feedback/Profiles" });

            _entries.Clear();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<FeedbackProfileSO>(path);
                if (profile != null)
                {
                    string label = profile.name.Replace("Feedback_", string.Empty);
                    _entries.Add(new FeedbackQuickTestEntry(label, profile));
                }
            }

            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
