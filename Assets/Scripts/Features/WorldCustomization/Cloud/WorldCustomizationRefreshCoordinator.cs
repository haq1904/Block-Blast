using System;
using BlockBlast.Features.PlayerSession;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    /// <summary>
    /// Bridges Game Center game result outcomes to World Customization cloud service invalidation.
    /// Whenever a game result yields an authoritative Game Center snapshot, invalidates WorldCustomization
    /// to require at least that Game Center revision on next sync.
    /// </summary>
    public sealed class WorldCustomizationRefreshCoordinator : IDisposable
    {
        private readonly IGameResultSubmissionService _submissionService;
        private readonly IWorldCustomizationCloudService _worldService;
        private bool _isStarted;

        public WorldCustomizationRefreshCoordinator(
            IGameResultSubmissionService submissionService,
            IWorldCustomizationCloudService worldService)
        {
            _submissionService = submissionService ?? throw new ArgumentNullException(nameof(submissionService));
            _worldService = worldService ?? throw new ArgumentNullException(nameof(worldService));
        }

        public void Start()
        {
            if (_isStarted) return;
            _submissionService.OnResultProcessed += HandleResultProcessed;
            _isStarted = true;
        }

        private void HandleResultProcessed(GameResultSubmissionOutcome outcome)
        {
            if (outcome == null || !outcome.HasAuthoritativeServerSnapshot)
            {
                return;
            }

            try
            {
                var snapshot = outcome.Response?.UpdatedSnapshot;
                if (snapshot == null) return;

                long revision = snapshot.Revision;
                if (revision >= 0)
                {
                    _worldService.Invalidate(revision);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[WorldCustomizationRefreshCoordinator] Error handling outcome: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (!_isStarted) return;
            _submissionService.OnResultProcessed -= HandleResultProcessed;
            _isStarted = false;
        }
    }
}
