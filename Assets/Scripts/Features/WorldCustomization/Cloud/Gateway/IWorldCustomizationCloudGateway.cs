using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Cloud.Gateway
{
    public interface IWorldCustomizationCloudGateway
    {
        Task<CloudOperationResult<SyncWorldCustomizationResponse>> SyncWorldCustomizationAsync(
            SyncWorldCustomizationRequest request,
            CancellationToken cancellationToken = default);

        Task<CloudOperationResult<SelectWorldResponse>> SelectWorldAsync(
            SelectWorldRequest request,
            CancellationToken cancellationToken = default);
    }
}
