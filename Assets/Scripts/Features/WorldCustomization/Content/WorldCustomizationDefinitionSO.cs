using System.Collections.Generic;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Content
{
    [CreateAssetMenu(
        fileName = "WorldDefinition",
        menuName = "BlockBlast/World Customization/World Definition")]
    public sealed class WorldCustomizationDefinitionSO : ScriptableObject
    {
        [SerializeField] private string _worldId = string.Empty;
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private Sprite _previewImage;
        [SerializeField] private bool _isVisible = true;
        [SerializeField] private int _minimumClientContentVersion = 1;
        [SerializeField] private List<WorldUnlockRequirementSO> _requirements = new();

        public string WorldId => _worldId;
        public string DisplayName => _displayName;
        public Sprite PreviewImage => _previewImage;
        public bool IsVisible => _isVisible;
        public int MinimumClientContentVersion => _minimumClientContentVersion;
        public IReadOnlyList<WorldUnlockRequirementSO> Requirements => _requirements;

        public void SetData(
            string worldId,
            string displayName,
            Sprite previewImage,
            bool isVisible = true,
            int minimumClientContentVersion = 1,
            IEnumerable<WorldUnlockRequirementSO> requirements = null)
        {
            _worldId = worldId;
            _displayName = displayName;
            _previewImage = previewImage;
            _isVisible = isVisible;
            _minimumClientContentVersion = minimumClientContentVersion;
            _requirements.Clear();
            if (requirements != null)
            {
                _requirements.AddRange(requirements);
            }
        }
    }
}
