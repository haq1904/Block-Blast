using BlockBlast.Features.Feedback.Audio;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;
using UnityEngine.Serialization;

namespace BlockBlast.Features.Feedback.Gameplay
{
    /// <summary>
    /// Configuration asset mapping Block Blast gameplay semantic moments to reusable FeedbackProfileSO assets.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayGameplayFeedbackConfig", menuName = "BlockBlast/Feedback/Play Gameplay Feedback Config")]
    public class PlayGameplayFeedbackConfigSO : ScriptableObject
    {
        [Tooltip("Feedback profile when a block is placed without clearing lines.")]
        [FormerlySerializedAs("_blockPlacedCue")]
        [SerializeField] private FeedbackProfileSO _blockPlacedProfile;

        [Tooltip("Feedback profile when exactly one line is cleared.")]
        [FormerlySerializedAs("_singleLineClearCue")]
        [SerializeField] private FeedbackProfileSO _singleLineClearProfile;

        [Tooltip("Feedback profile when multiple lines are cleared simultaneously.")]
        [FormerlySerializedAs("_multiLineClearCue")]
        [SerializeField] private FeedbackProfileSO _multiLineClearProfile;

        [Tooltip("Minimum number of lines to qualify for the multi-line clear profile.")]
        [SerializeField, Min(2)] private int _multiLineMinimum = 2;

        [Tooltip("Feedback profile when no moves remain (game over).")]
        [FormerlySerializedAs("_gameOverCue")]
        [SerializeField] private FeedbackProfileSO _gameOverProfile;

        [Tooltip("Feedback profile when the board is completely cleared (all clear).")]
        [FormerlySerializedAs("_allClearCue")]
        [SerializeField] private FeedbackProfileSO _allClearProfile;

        [Header("Line Clear Audio Escalation")]
        [Tooltip("Optional escalating audio configuration played on line clears (replaces static clearSound when active).")]
        [SerializeField] private LineClearAudioEscalationConfigSO _lineClearAudioConfig;

        public FeedbackProfileSO BlockPlacedProfile => _blockPlacedProfile;
        public FeedbackProfileSO SingleLineClearProfile => _singleLineClearProfile;
        public FeedbackProfileSO MultiLineClearProfile => _multiLineClearProfile;
        public int MultiLineMinimum => _multiLineMinimum;
        public FeedbackProfileSO GameOverProfile => _gameOverProfile;
        public FeedbackProfileSO AllClearProfile => _allClearProfile;
        public LineClearAudioEscalationConfigSO LineClearAudioConfig => _lineClearAudioConfig;

        public void ConfigureForTest(
            FeedbackProfileSO blockPlacedProfile,
            FeedbackProfileSO singleLineClearProfile,
            FeedbackProfileSO multiLineClearProfile,
            int multiLineMinimum,
            FeedbackProfileSO gameOverProfile,
            FeedbackProfileSO allClearProfile = null,
            LineClearAudioEscalationConfigSO lineClearAudioConfig = null)
        {
            _blockPlacedProfile = blockPlacedProfile;
            _singleLineClearProfile = singleLineClearProfile;
            _multiLineClearProfile = multiLineClearProfile;
            _multiLineMinimum = Mathf.Max(2, multiLineMinimum);
            _gameOverProfile = gameOverProfile;
            _allClearProfile = allClearProfile;
            _lineClearAudioConfig = lineClearAudioConfig;
        }
    }
}
