using BlockBlast.Features.Feedback.Common;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Gameplay
{
    /// <summary>
    /// Configuration asset mapping Block Blast gameplay semantic moments to reusable FeedbackCueSO assets.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayGameplayFeedbackConfig", menuName = "BlockBlast/Feedback/Play Gameplay Feedback Config")]
    public class PlayGameplayFeedbackConfigSO : ScriptableObject
    {
        [Tooltip("Feedback cue when a block is placed without clearing lines.")]
        [SerializeField] private FeedbackCueSO _blockPlacedCue;

        [Tooltip("Feedback cue when exactly one line is cleared.")]
        [SerializeField] private FeedbackCueSO _singleLineClearCue;

        [Tooltip("Feedback cue when multiple lines are cleared simultaneously.")]
        [SerializeField] private FeedbackCueSO _multiLineClearCue;

        [Tooltip("Minimum number of lines to qualify for the multi-line clear cue.")]
        [SerializeField, Min(2)] private int _multiLineMinimum = 2;

        [Tooltip("Feedback cue when no moves remain (game over).")]
        [SerializeField] private FeedbackCueSO _gameOverCue;

        [Tooltip("Feedback cue when the board is completely cleared (all clear).")]
        [SerializeField] private FeedbackCueSO _allClearCue;

        public FeedbackCueSO BlockPlacedCue => _blockPlacedCue;
        public FeedbackCueSO SingleLineClearCue => _singleLineClearCue;
        public FeedbackCueSO MultiLineClearCue => _multiLineClearCue;
        public int MultiLineMinimum => _multiLineMinimum;
        public FeedbackCueSO GameOverCue => _gameOverCue;
        public FeedbackCueSO AllClearCue => _allClearCue;

        public void ConfigureForTest(
            FeedbackCueSO blockPlacedCue,
            FeedbackCueSO singleLineClearCue,
            FeedbackCueSO multiLineClearCue,
            int multiLineMinimum,
            FeedbackCueSO gameOverCue,
            FeedbackCueSO allClearCue = null)
        {
            _blockPlacedCue = blockPlacedCue;
            _singleLineClearCue = singleLineClearCue;
            _multiLineClearCue = multiLineClearCue;
            _multiLineMinimum = Mathf.Max(2, multiLineMinimum);
            _gameOverCue = gameOverCue;
            _allClearCue = allClearCue;
        }
    }
}
