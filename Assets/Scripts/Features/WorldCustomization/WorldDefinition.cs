using System;
using System.Collections.Generic;
using BlockBlast.Features.WorldCustomization.Content;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization
{
    [Serializable]
    public sealed class WorldDefinition
    {
        [SerializeField] private string _id = string.Empty;
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private Sprite _previewImage;
        [SerializeField] private int _minimumClientContentVersion = 1;
        [SerializeField] private List<WorldUnlockRequirementSO> _requirements = new();
        [SerializeField] private string _contentScenePath = string.Empty;

        public string Id => _id;
        public string DisplayName => _displayName;
        public Sprite PreviewImage => _previewImage;
        public int MinimumClientContentVersion => _minimumClientContentVersion;
        public IReadOnlyList<WorldUnlockRequirementSO> Requirements => _requirements;
        public string ContentScenePath => _contentScenePath;

        public WorldDefinition() { }

        public WorldDefinition(
            string id,
            string displayName,
            Sprite previewImage,
            string contentScenePath,
            int minimumClientContentVersion = 1,
            IEnumerable<WorldUnlockRequirementSO> requirements = null)
        {
            _id = id;
            _displayName = displayName;
            _previewImage = previewImage;
            _contentScenePath = contentScenePath;
            _minimumClientContentVersion = minimumClientContentVersion;
            _requirements = requirements != null ? new List<WorldUnlockRequirementSO>(requirements) : new List<WorldUnlockRequirementSO>();
        }

        public void SetData(
            string id,
            string displayName,
            Sprite previewImage,
            string contentScenePath,
            int minimumClientContentVersion = 1,
            IEnumerable<WorldUnlockRequirementSO> requirements = null)
        {
            _id = id;
            _displayName = displayName;
            _previewImage = previewImage;
            _contentScenePath = contentScenePath;
            _minimumClientContentVersion = minimumClientContentVersion;
            _requirements.Clear();
            if (requirements != null)
            {
                _requirements.AddRange(requirements);
            }
        }
    }
}
