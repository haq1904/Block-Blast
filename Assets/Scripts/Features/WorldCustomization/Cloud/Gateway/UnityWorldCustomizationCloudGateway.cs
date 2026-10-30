using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.CloudServices.Gateway;
using Unity.Services.CloudCode.GeneratedBindings;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;

namespace BlockBlast.Features.WorldCustomization.Cloud.Gateway
{
    public sealed class UnityWorldCustomizationCloudGateway : IWorldCustomizationCloudGateway
    {
        private readonly WorldCustomizationModuleBindings _bindings;

        public UnityWorldCustomizationCloudGateway()
            : this(new WorldCustomizationModuleBindings())
        {
        }

        public UnityWorldCustomizationCloudGateway(WorldCustomizationModuleBindings bindings)
        {
            _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        }

        public async Task<CloudOperationResult<SyncWorldCustomizationResponse>> SyncWorldCustomizationAsync(
            SyncWorldCustomizationRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                return CloudOperationResult<SyncWorldCustomizationResponse>.Failure(
                    CloudFailureKind.InvalidPayload,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.InvalidPayload);
            }

            try
            {
                var response = await _bindings.SyncWorldCustomization(request);
                return CloudOperationResult<SyncWorldCustomizationResponse>.Success(response);
            }
            catch (Exception ex)
            {
                var classification = UnityCloudFailureClassifier.Classify(ex);
                return CloudOperationResult<SyncWorldCustomizationResponse>.Failure(
                    classification.Kind,
                    classification.IsRetryable,
                    classification.ErrorCode,
                    classification.RetryAfterSeconds);
            }
        }

        public async Task<CloudOperationResult<SelectWorldResponse>> SelectWorldAsync(
            SelectWorldRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                return CloudOperationResult<SelectWorldResponse>.Failure(
                    CloudFailureKind.InvalidPayload,
                    false,
                    WorldCustomizationCloudConstants.ErrorCodes.InvalidPayload);
            }

            try
            {
                var response = await _bindings.SelectWorld(request);
                return CloudOperationResult<SelectWorldResponse>.Success(response);
            }
            catch (Exception ex)
            {
                var classification = UnityCloudFailureClassifier.Classify(ex);
                return CloudOperationResult<SelectWorldResponse>.Failure(
                    classification.Kind,
                    classification.IsRetryable,
                    classification.ErrorCode,
                    classification.RetryAfterSeconds);
            }
        }
    }
}
