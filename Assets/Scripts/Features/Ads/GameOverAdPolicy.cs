using System;
using UnityEngine;

namespace BlockBlast.Features.Ads
{
    /// <summary>
    /// Tracks run completions and revive eligibility for Game Over ad decisions.
    /// Threshold for interstitial is selected uniformly from inclusive integers [3, 5]
    /// and rerolled after each interstitial attempt.
    /// Rewarded revive is permitted at most once per gameplay run.
    /// </summary>
    public sealed class GameOverAdPolicy
    {
        public const int MinThreshold = 3;
        public const int MaxThreshold = 5;

        private readonly Func<int> _thresholdGenerator;
        private int _completedGamesCount;
        private int _currentThreshold;
        private bool _reviveUsedInCurrentRun;

        public int CompletedGamesCount => _completedGamesCount;
        public int CurrentThreshold => _currentThreshold;
        public bool ReviveUsedInCurrentRun => _reviveUsedInCurrentRun;
        public bool CanOfferRevive => !_reviveUsedInCurrentRun;
        public bool IsInterstitialEligible => _completedGamesCount >= _currentThreshold;

        public GameOverAdPolicy(Func<int> thresholdGenerator = null)
        {
            _thresholdGenerator = thresholdGenerator ?? DefaultThresholdGenerator;
            RerollThreshold();
        }

        public void RecordCompletedGame()
        {
            _completedGamesCount++;
        }

        public void OnInterstitialAttempted()
        {
            _completedGamesCount = 0;
            RerollThreshold();
        }

        public void MarkReviveUsed()
        {
            _reviveUsedInCurrentRun = true;
        }

        public void ResetRunState()
        {
            _reviveUsedInCurrentRun = false;
        }

        private void RerollThreshold()
        {
            int next = _thresholdGenerator();
            if (next < MinThreshold) next = MinThreshold;
            if (next > MaxThreshold) next = MaxThreshold;
            _currentThreshold = next;
        }

        private static int DefaultThresholdGenerator()
        {
            // UnityEngine.Random.Range(3, 6) returns 3, 4, or 5 uniformly.
            return UnityEngine.Random.Range(MinThreshold, MaxThreshold + 1);
        }
    }
}
