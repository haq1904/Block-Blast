using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.PlayerCloud;

namespace BlockBlast.Features.PlayerIdentity.Integration
{
    public sealed class PlayerCloudIdentityDataParticipant : IIdentityScopedDataParticipant
    {
        private readonly IPlayerCloudService _cloudService;

        public string ParticipantName => "PlayerCloud";

        public PlayerCloudIdentityDataParticipant(IPlayerCloudService cloudService)
        {
            _cloudService = cloudService ?? throw new ArgumentNullException(nameof(cloudService));
        }

        public async Task<CloudOperationResult<bool>> ClearForIdentityChangeAsync(CancellationToken cancellationToken = default)
        {
            var result = await _cloudService.ResetForIdentityChangeAsync(cancellationToken);
            if (!result.IsSuccess)
            {
                return CloudOperationResult<bool>.Failure(
                    result.FailureKind,
                    result.IsRetryable,
                    result.ErrorCode,
                    result.RetryAfterSeconds);
            }

            return CloudOperationResult<bool>.Success(true);
        }

        public async Task<CloudOperationResult<bool>> RefreshAfterIdentityChangeAsync(CancellationToken cancellationToken = default)
        {
            var result = await _cloudService.LoadSnapshotAsync(cancellationToken);
            if (!result.IsSuccess)
            {
                return CloudOperationResult<bool>.Failure(
                    result.FailureKind,
                    result.IsRetryable,
                    result.ErrorCode,
                    result.RetryAfterSeconds);
            }

            return CloudOperationResult<bool>.Success(true);
        }
    }
}
