using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;

namespace BlockBlast.Features.PlayerIdentity.Integration
{
    public interface IIdentityScopedDataParticipant
    {
        string ParticipantName { get; }
        Task<CloudOperationResult<bool>> ClearForIdentityChangeAsync(CancellationToken cancellationToken = default);
        Task<CloudOperationResult<bool>> RefreshAfterIdentityChangeAsync(CancellationToken cancellationToken = default);
    }
}
