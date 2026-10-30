using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Content
{
    [CreateAssetMenu(
        fileName = "WorldUnlockRequirement",
        menuName = "BlockBlast/World Customization/Unlock Requirement")]
    public sealed class WorldUnlockRequirementSO : ScriptableObject
    {
        [SerializeField] private string _requirementId = string.Empty;
        [SerializeField] private string _titleTemplate = string.Empty;
        [SerializeField] private string _progressSourceId = string.Empty;
        [SerializeField] private long _targetValue = 1;

        public string RequirementId => _requirementId;
        public string TitleTemplate => _titleTemplate;
        public string ProgressSourceId => _progressSourceId;
        public long TargetValue => _targetValue;

        public void SetData(string requirementId, string titleTemplate, string progressSourceId, long targetValue)
        {
            _requirementId = requirementId;
            _titleTemplate = titleTemplate;
            _progressSourceId = progressSourceId;
            _targetValue = targetValue;
        }
    }
}
