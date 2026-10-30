using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;

namespace BlockBlast.Features.PlayerIdentity.Integration
{
    public sealed class IdentityScopedDataCoordinator
    {
        private readonly IReadOnlyList<IIdentityScopedDataParticipant> _participants;

        public IReadOnlyList<IIdentityScopedDataParticipant> Participants => _participants;

        public IdentityScopedDataCoordinator(IReadOnlyList<IIdentityScopedDataParticipant> participants)
        {
            _participants = participants ?? Array.Empty<IIdentityScopedDataParticipant>();
        }

        public async Task<CloudOperationResult<bool>> ClearAllAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _participants.Count; i++)
            {
                var participant = _participants[i];
                if (participant == null) continue;

                var result = await participant.ClearForIdentityChangeAsync(cancellationToken);
                if (!result.IsSuccess)
                {
                    return CloudOperationResult<bool>.Failure(
                        result.FailureKind,
                        result.IsRetryable,
                        result.ErrorCode,
                        result.RetryAfterSeconds);
                }
            }

            return CloudOperationResult<bool>.Success(true);
        }

        public async Task RefreshAllAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _participants.Count; i++)
            {
                var participant = _participants[i];
                if (participant == null) continue;

                try
                {
                    await participant.RefreshAfterIdentityChangeAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"[IdentityScopedDataCoordinator] Best-effort refresh failed for '{participant.ParticipantName}': {ex.Message}");
                }
            }
        }
    }
}
