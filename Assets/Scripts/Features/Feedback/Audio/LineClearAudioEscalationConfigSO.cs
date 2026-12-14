using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Audio
{
    public enum LineClearAudioPackSelectionMode
    {
        Fixed = 0,
        RandomPerSession = 1
    }

    /// <summary>
    /// Configuration asset controlling active Line Clear escalation audio pack selection
    /// (Fixed or RandomPerSession with no immediate back-to-back repeats),
    /// consecutive-clear grace window, and simultaneous multi-line tier bonus (Option 1A).
    /// </summary>
    [CreateAssetMenu(fileName = "LineClearAudioEscalationConfig", menuName = "BlockBlast/Audio/Line Clear Audio Escalation Config")]
    public sealed class LineClearAudioEscalationConfigSO : ScriptableObject
    {
        [Header("Pack Selection")]
        [Tooltip("Fixed always uses Active Pack. RandomPerSession picks a random pack from Pack Pool at the start of each game session without repeating the previous session.")]
        [SerializeField] private LineClearAudioPackSelectionMode _selectionMode = LineClearAudioPackSelectionMode.RandomPerSession;

        [Tooltip("Fallback or pinned Line Clear audio pack used in Fixed mode (or when Pack Pool is empty).")]
        [SerializeField] private LineClearAudioPackSO _activePack;

        [Tooltip("Pool of Line Clear audio packs randomly chosen per game session in RandomPerSession mode.")]
        [SerializeField] private LineClearAudioPackSO[] _packPool;

        [Header("Escalation Rules")]
        [Tooltip("Consecutive non-clearing placements allowed before the audio streak resets to Tier 1 (matches ScoreConfiguration.comboGraceTurns).")]
        [SerializeField, Min(1)] private int _graceTurns = 3;

        [Tooltip("Additional escalation tiers added per extra line cleared simultaneously (Option 1A: 2 lines = +1, 3 lines = +2).")]
        [SerializeField, Min(0)] private int _multiLineBonusPerExtraLine = 1;

        [Tooltip("When enabled, plays the pack's dedicated All Clear climax clip when the board is completely emptied.")]
        [SerializeField] private bool _useAllClearClip = true;

        public LineClearAudioPackSelectionMode SelectionMode => _selectionMode;
        public LineClearAudioPackSO ActivePack => _activePack;
        public LineClearAudioPackSO[] PackPool => _packPool;
        public int GraceTurns => Mathf.Max(1, _graceTurns);
        public int MultiLineBonusPerExtraLine => Mathf.Max(0, _multiLineBonusPerExtraLine);
        public bool UseAllClearClip => _useAllClearClip;

        public bool HasAnyPlayablePack
        {
            get
            {
                if (_activePack != null && _activePack.HasPlayableClip)
                {
                    return true;
                }

                if (_packPool == null)
                {
                    return false;
                }

                for (int i = 0; i < _packPool.Length; i++)
                {
                    if (_packPool[i] != null && _packPool[i].HasPlayableClip)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public LineClearAudioPackSO SelectPackForSession(
            LineClearAudioPackSO previousSessionPack = null,
            Func<int, int> randomIndexProvider = null)
        {
            if (_selectionMode == LineClearAudioPackSelectionMode.Fixed)
            {
                if (_activePack != null && _activePack.HasPlayableClip)
                {
                    return _activePack;
                }

                return FindFirstPlayableInPool();
            }

            var candidates = new List<LineClearAudioPackSO>();
            if (_packPool != null)
            {
                for (int i = 0; i < _packPool.Length; i++)
                {
                    LineClearAudioPackSO candidate = _packPool[i];
                    if (candidate != null && candidate.HasPlayableClip && !candidates.Contains(candidate))
                    {
                        candidates.Add(candidate);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return _activePack != null && _activePack.HasPlayableClip ? _activePack : null;
            }

            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            if (previousSessionPack != null)
            {
                candidates.Remove(previousSessionPack);
            }

            if (candidates.Count == 0)
            {
                return previousSessionPack;
            }

            int pickedIndex = randomIndexProvider != null
                ? Mathf.Clamp(randomIndexProvider(candidates.Count), 0, candidates.Count - 1)
                : UnityEngine.Random.Range(0, candidates.Count);

            return candidates[pickedIndex];
        }

        public void ConfigureForTest(
            LineClearAudioPackSO activePack,
            int graceTurns = 3,
            int multiLineBonusPerExtraLine = 1,
            bool useAllClearClip = true,
            LineClearAudioPackSelectionMode selectionMode = LineClearAudioPackSelectionMode.Fixed,
            LineClearAudioPackSO[] packPool = null)
        {
            _selectionMode = selectionMode;
            _activePack = activePack;
            _packPool = packPool;
            _graceTurns = Mathf.Max(1, graceTurns);
            _multiLineBonusPerExtraLine = Mathf.Max(0, multiLineBonusPerExtraLine);
            _useAllClearClip = useAllClearClip;
        }

        private LineClearAudioPackSO FindFirstPlayableInPool()
        {
            if (_packPool == null)
            {
                return null;
            }

            for (int i = 0; i < _packPool.Length; i++)
            {
                if (_packPool[i] != null && _packPool[i].HasPlayableClip)
                {
                    return _packPool[i];
                }
            }

            return null;
        }
    }
}
