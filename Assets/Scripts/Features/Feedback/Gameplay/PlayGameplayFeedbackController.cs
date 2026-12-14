using System.Collections.Generic;
using BlockBlast.Features.Feedback.Audio;
using BlockBlast.Features.Feedback.Common;
using UnityEngine;

namespace BlockBlast.Features.Feedback.Gameplay
{
    /// <summary>
    /// Coordinates tactile and screen shake feedback during gameplay sessions
    /// in response to block placement, line clears, and game-over events.
    /// </summary>
    public class PlayGameplayFeedbackController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PlayGameplayFeedbackConfigSO _config;

        [Header("Scene References")]
        [SerializeField] private GridView _gridView;

        private readonly struct ClearPresentation
        {
            public readonly int TotalLines;
            public readonly Vector3 Origin;

            public ClearPresentation(int totalLines, Vector3 origin)
            {
                TotalLines = totalLines;
                Origin = origin;
            }
        }

        private readonly struct ClearResolution
        {
            public readonly int TotalLinesCleared;
            public readonly bool IsAllClear;
            public readonly LineClearAudioCue AudioCue;

            public ClearResolution(int totalLinesCleared, bool isAllClear, LineClearAudioCue audioCue)
            {
                TotalLinesCleared = totalLinesCleared;
                IsAllClear = isAllClear;
                AudioCue = audioCue;
            }
        }

        private readonly Queue<ClearPresentation> _pendingClearPresentations = new Queue<ClearPresentation>();
        private readonly Queue<ClearResolution> _pendingClearResolutions = new Queue<ClearResolution>();
        private readonly LineClearAudioEscalationModel _clearAudioModel = new LineClearAudioEscalationModel();

        private static LineClearAudioPackSO s_lastSessionAudioPack;

        private IGridService _gridService;
        private ISpawnService _spawnService;
        private IScoreService _scoreService;
        private ISoundFXService _soundService;
        private LineClearAudioPackSO _sessionAudioPack;
        private FeedbackProfilePlayer _feedbackPlayer;
        private Vector3 _lastPlacedWorldCenter = Vector3.zero;
        private bool _hasPlayedGameOverCue;
        private bool _isInitialized;

        public PlayGameplayFeedbackConfigSO Config => _config;
        public GridView GridView => _gridView;
        public bool HasPlayedGameOverCue => _hasPlayedGameOverCue;
        public LineClearAudioEscalationModel ClearAudioModel => _clearAudioModel;
        public LineClearAudioPackSO ActiveSessionAudioPack => _sessionAudioPack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSessionAudioPack()
        {
            s_lastSessionAudioPack = null;
        }

        private void Awake()
        {
            if (_feedbackPlayer == null)
            {
                _feedbackPlayer = new FeedbackProfilePlayer();
            }
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                ServiceLocator.TryGet(out _gridService);
                ServiceLocator.TryGet(out _spawnService);
                ServiceLocator.TryGet(out _scoreService);
                ServiceLocator.TryGet(out _soundService);

                if (_gridView == null)
                {
                    _gridView = FindAnyObjectByType<GridView>();
                }

                SubscribeEvents();
                ResolveSessionAudioPack();
                SyncGridDefaultLineClearSfxSuppression();
                _isInitialized = true;
            }
        }

        private void OnDestroy()
        {
            if (_gridView != null)
            {
                _gridView.SuppressDefaultLineClearSfx = false;
            }

            UnsubscribeEvents();
            ClearPendingClearFeedback();
            _clearAudioModel.Reset();
        }

        public void SetSoundServiceForTest(ISoundFXService soundService)
        {
            _soundService = soundService;
        }

        public void InitializeForTest(
            PlayGameplayFeedbackConfigSO config,
            FeedbackProfilePlayer feedbackPlayer,
            IGridService gridService,
            ISpawnService spawnService,
            GridView gridView = null,
            ISoundFXService soundService = null,
            IScoreService scoreService = null)
        {
            UnsubscribeEvents();
            ClearPendingClearFeedback();
            _clearAudioModel.Reset();

            _config = config;
            _feedbackPlayer = feedbackPlayer;
            _gridService = gridService;
            _spawnService = spawnService;
            _gridView = gridView;
            _soundService = soundService;
            _scoreService = scoreService;

            SubscribeEvents();
            ResolveSessionAudioPack();
            SyncGridDefaultLineClearSfxSuppression();
            _isInitialized = true;
        }

        private void SubscribeEvents()
        {
            if (_gridService != null)
            {
                _gridService.OnBlockPlaced += HandleBlockPlaced;
                _gridService.OnPlacementResolved += HandlePlacementResolved;
            }

            if (_gridView != null)
            {
                _gridView.OnLineClearPresentationStarted += HandleLineClearPresentation;
            }

            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft += HandleNoMovesLeft;
            }

            if (_scoreService != null)
            {
                _scoreService.OnComboChanged += HandleComboChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (_gridService != null)
            {
                _gridService.OnBlockPlaced -= HandleBlockPlaced;
                _gridService.OnPlacementResolved -= HandlePlacementResolved;
            }

            if (_gridView != null)
            {
                _gridView.OnLineClearPresentationStarted -= HandleLineClearPresentation;
            }

            if (_spawnService != null)
            {
                _spawnService.OnNoMovesLeft -= HandleNoMovesLeft;
            }

            if (_scoreService != null)
            {
                _scoreService.OnComboChanged -= HandleComboChanged;
            }
        }

        private void HandleBlockPlaced(List<CellPlacementData> placedCells)
        {
            if (placedCells != null && placedCells.Count > 0 && _gridService != null)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < placedCells.Count; i++)
                {
                    sum += _gridService.GetWorldPositionFromGrid(placedCells[i].gridPos);
                }
                _lastPlacedWorldCenter = sum / placedCells.Count;
            }
        }

        private void HandlePlacementResolved(int tilesPlaced, int totalLinesCleared, bool isAllClear)
        {
            _hasPlayedGameOverCue = false;
            SyncGridDefaultLineClearSfxSuppression();

            LineClearAudioCue audioCue = RecordLineClearAudioPlacement(totalLinesCleared, isAllClear);

            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            // Only trigger placement feedback if no lines were cleared (clears provide their own stronger feedback)
            if (totalLinesCleared == 0)
            {
                _feedbackPlayer.TryPlay(_config.BlockPlacedProfile, _lastPlacedWorldCenter);
                return;
            }

            _pendingClearResolutions.Enqueue(new ClearResolution(totalLinesCleared, isAllClear, audioCue));
            DispatchReadyClearFeedback();
        }

        private void HandleLineClearPresentation(int totalLines, Vector3 origin)
        {
            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            _pendingClearPresentations.Enqueue(new ClearPresentation(totalLines, origin));
            DispatchReadyClearFeedback();
        }

        private void DispatchReadyClearFeedback()
        {
            if (_config == null || _feedbackPlayer == null)
            {
                return;
            }

            while (_pendingClearPresentations.Count > 0 && _pendingClearResolutions.Count > 0)
            {
                ClearPresentation presentation = _pendingClearPresentations.Dequeue();
                ClearResolution resolution = _pendingClearResolutions.Dequeue();

                FeedbackProfileSO targetProfile = resolution.IsAllClear
                    ? _config.AllClearProfile
                    : resolution.TotalLinesCleared >= _config.MultiLineMinimum
                        ? _config.MultiLineClearProfile
                        : _config.SingleLineClearProfile;

                _feedbackPlayer.TryPlay(targetProfile, presentation.Origin);
                TryPlayLineClearAudio(resolution.AudioCue);
            }
        }

        private void HandleComboChanged(int currentCombo)
        {
            if (currentCombo <= 0 && (_scoreService == null || !_scoreService.IsPrewarmed))
            {
                _clearAudioModel.Reset();
            }
        }

        private LineClearAudioCue RecordLineClearAudioPlacement(int totalLinesCleared, bool isAllClear)
        {
            LineClearAudioEscalationConfigSO audioConfig = _config != null ? _config.LineClearAudioConfig : null;
            LineClearAudioPackSO activePack = ResolveActiveLineClearPack();
            if (audioConfig == null || activePack == null || !activePack.HasPlayableClip)
            {
                return default;
            }

            return _clearAudioModel.RecordPlacement(
                totalLinesCleared,
                isAllClear,
                audioConfig.GraceTurns,
                audioConfig.MultiLineBonusPerExtraLine,
                activePack.TierCount);
        }

        private void TryPlayLineClearAudio(LineClearAudioCue cue)
        {
            if (!cue.ShouldPlay || _config == null)
            {
                return;
            }

            LineClearAudioEscalationConfigSO audioConfig = _config.LineClearAudioConfig;
            LineClearAudioPackSO activePack = ResolveActiveLineClearPack();
            if (audioConfig == null || activePack == null)
            {
                return;
            }

            if (_soundService == null)
            {
                ServiceLocator.TryGet(out _soundService);
            }

            if (_soundService == null)
            {
                return;
            }

            if (activePack.TryResolveClip(cue.TierIndex, cue.IsAllClear, audioConfig.UseAllClearClip, out AudioClip clip, out float volume))
            {
                _soundService.PlaySound(clip, volume);
            }
        }

        private void ResolveSessionAudioPack()
        {
            LineClearAudioEscalationConfigSO audioConfig = _config != null ? _config.LineClearAudioConfig : null;
            if (audioConfig == null || !audioConfig.HasAnyPlayablePack)
            {
                _sessionAudioPack = null;
                return;
            }

            _sessionAudioPack = audioConfig.SelectPackForSession(s_lastSessionAudioPack);
            if (_sessionAudioPack != null)
            {
                s_lastSessionAudioPack = _sessionAudioPack;
            }
        }

        private LineClearAudioPackSO ResolveActiveLineClearPack()
        {
            LineClearAudioEscalationConfigSO audioConfig = _config != null ? _config.LineClearAudioConfig : null;
            if (audioConfig == null)
            {
                return null;
            }

            if (audioConfig.SelectionMode == LineClearAudioPackSelectionMode.Fixed)
            {
                return audioConfig.SelectPackForSession();
            }

            if (_sessionAudioPack == null)
            {
                ResolveSessionAudioPack();
            }

            return _sessionAudioPack;
        }

        private void SyncGridDefaultLineClearSfxSuppression()
        {
            if (_gridView == null)
            {
                return;
            }

            LineClearAudioPackSO activePack = ResolveActiveLineClearPack();
            _gridView.SuppressDefaultLineClearSfx = activePack != null && activePack.HasPlayableClip;
        }

        private void ClearPendingClearFeedback()
        {
            _pendingClearPresentations.Clear();
            _pendingClearResolutions.Clear();
        }

        private void HandleNoMovesLeft()
        {
            if (_hasPlayedGameOverCue || _config == null || _feedbackPlayer == null)
            {
                return;
            }

            _hasPlayedGameOverCue = true;
            Vector3 cuePosition = _lastPlacedWorldCenter != Vector3.zero ? _lastPlacedWorldCenter : transform.position;
            _feedbackPlayer.TryPlay(_config.GameOverProfile, cuePosition);
        }
    }
}
