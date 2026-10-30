using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;

namespace BlockBlast.Features.WorldCustomization.Cloud
{
    public interface IWorldCustomizationCloudService
    {
        event Action<WorldCustomizationCloudState> StateChanged;
        WorldCustomizationCloudState State { get; }

        Task<CloudOperationResult<WorldCustomizationSnapshot>> SyncAsync(
            CancellationToken cancellationToken = default);

        Task<CloudOperationResult<WorldSelectionCommandResult>> SelectWorldAsync(
            string worldId,
            long expectedWorldStateRevision,
            CancellationToken cancellationToken = default);

        void Invalidate(long minimumGameCenterRevision);

        Task<CloudOperationResult<WorldCustomizationSnapshot>> ResetForIdentityChangeAsync(
            CancellationToken cancellationToken = default);
    }
}
