using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.WorldCustomization.Cloud;

namespace BlockBlast.Features.PlayerIdentity.Integration
{
    public sealed class WorldCustomizationIdentityDataParticipant : IIdentityScopedDataParticipant
    {
        private readonly IWorldCustomizationCloudService _worldService;

        public string ParticipantName => "WorldCustomization";

        public WorldCustomizationIdentityDataParticipant(IWorldCustomizationCloudService worldService)
        {
            _worldService = worldService ?? throw new ArgumentNullException(nameof(worldService));
        }

        public async Task<CloudOperationResult<bool>> ClearForIdentityChangeAsync(CancellationToken cancellationToken = default)
        {
            var result = await _worldService.ResetForIdentityChangeAsync(cancellationToken);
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
            var result = await _worldService.SyncAsync(cancellationToken);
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
