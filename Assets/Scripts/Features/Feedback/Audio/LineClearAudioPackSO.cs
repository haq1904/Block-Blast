using UnityEngine;

namespace BlockBlast.Features.Feedback.Audio
{
    /// <summary>
    /// Data-driven audio pack containing ascending pre-rendered Line Clear SFX tiers
    /// and an optional dedicated All Clear climax clip.
    /// </summary>
    [CreateAssetMenu(fileName = "LineClearAudioPack", menuName = "BlockBlast/Audio/Line Clear Audio Pack")]
    public sealed class LineClearAudioPackSO : ScriptableObject
    {
        [Header("Pack Identity")]
        [Tooltip("Human-readable name displayed in Editor audition tools.")]
        [SerializeField] private string _displayName = "New Line Clear Pack";

        [Header("Escalation Clips (Lowest -> Highest)")]
        [Tooltip("Ordered ascending line-clear audio clips played sequentially as the player sustains a streak.")]
        [SerializeField] private AudioClip[] _escalationClips;

        [Tooltip("Optional dedicated clip played when the player clears the entire board (All Clear).")]
        [SerializeField] private AudioClip _allClearClip;

        [Header("Playback")]
        [Tooltip("Playback volume multiplier applied via ISoundFXService.PlaySound.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.95f;

        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? name : _displayName;
        public AudioClip[] EscalationClips => _escalationClips;
        public AudioClip AllClearClip => _allClearClip;
        public float Volume => _volume;
        public int TierCount => _escalationClips != null ? _escalationClips.Length : 0;

        public bool HasPlayableClip
        {
            get
            {
                if (_allClearClip != null)
                {
                    return true;
                }

                if (_escalationClips == null)
                {
                    return false;
                }

                for (int i = 0; i < _escalationClips.Length; i++)
                {
                    if (_escalationClips[i] != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool TryResolveClip(
            int tierIndex,
            bool isAllClear,
            bool allowAllClearClip,
            out AudioClip clip,
            out float volume)
        {
            volume = Mathf.Clamp01(_volume);

            if (isAllClear && allowAllClearClip && _allClearClip != null)
            {
                clip = _allClearClip;
                return true;
            }

            if (_escalationClips != null && _escalationClips.Length > 0)
            {
                int clampedIndex = Mathf.Clamp(tierIndex, 0, _escalationClips.Length - 1);

                for (int i = clampedIndex; i >= 0; i--)
                {
                    if (_escalationClips[i] != null)
                    {
                        clip = _escalationClips[i];
                        return true;
                    }
                }

                for (int i = clampedIndex + 1; i < _escalationClips.Length; i++)
                {
                    if (_escalationClips[i] != null)
                    {
                        clip = _escalationClips[i];
                        return true;
                    }
                }
            }

            if (_allClearClip != null)
            {
                clip = _allClearClip;
                return true;
            }

            clip = null;
            return false;
        }

        public void ConfigureForTest(
            string displayName,
            AudioClip[] escalationClips,
            AudioClip allClearClip = null,
            float volume = 0.95f)
        {
            _displayName = displayName;
            _escalationClips = escalationClips;
            _allClearClip = allClearClip;
            _volume = Mathf.Clamp01(volume);
        }
    }
}
