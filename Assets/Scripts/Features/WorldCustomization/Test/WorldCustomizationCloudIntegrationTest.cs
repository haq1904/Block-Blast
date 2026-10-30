using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BlockBlast.Features.WorldCustomization.Cloud;
using BlockBlast.Features.WorldCustomization.Cloud.Gateway;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.CloudCode.GeneratedBindings;
using Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.WorldCustomization.Contracts;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using GeneratedGameCenterContracts = Unity.Services.CloudCode.GeneratedBindings.CubePuzzle3DPlayerData.Contracts;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public sealed class WorldCustomizationCloudIntegrationTest
    {
        private const string EnvironmentName = "development";

        [Test]
        [Explicit("Mutates UGS development only.")]
        public async Task Development_WorldCustomizationTrustedFlow_IsSecureAndRevisionConsistent()
        {
            if (!UnityEngine.Application.isPlaying)
            {
                Assert.Ignore("Unity Services initialization requires PlayMode or one-shot runner.");
                return;
            }

            var options = new InitializationOptions();
            options.SetEnvironmentName(EnvironmentName);

            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            Assert.IsTrue(AuthenticationService.Instance.IsSignedIn, "Player must be authenticated anonymously.");

            // 1. Negative probe: Player Write to Default Player Data must fail under deny policy
            string probeKey = $"access_control_world_probe_{Guid.NewGuid():N}";
            var probePayload = new Dictionary<string, object>
            {
                { probeKey, "probe_denied_value" }
            };

            bool directWriteFailed = false;
            try
            {
                await CloudSaveService.Instance.Data.Player.SaveAsync(probePayload);
            }
            catch (CloudSaveException ex)
            {
                directWriteFailed = true;
                Assert.IsNotNull(ex, "Expected CloudSaveException on denied write.");
            }
            catch (Exception)
            {
                directWriteFailed = true;
            }

            Assert.IsTrue(directWriteFailed, "Direct Default Player Data write by Player must be denied by access control policy.");

            // 2. Positive probe: SyncWorldCustomization through Cloud Code
            var gateway = new UnityWorldCustomizationCloudGateway();
            var syncRequest = new SyncWorldCustomizationRequest
            {
                ProtocolVersion = WorldCustomizationCloudConstants.ProtocolVersion,
                ClientContentVersion = 1
            };

            var syncResult = await gateway.SyncWorldCustomizationAsync(syncRequest);
            Assert.IsTrue(syncResult.IsSuccess, $"SyncWorldCustomization must succeed: {syncResult.ErrorCode}");
            Assert.IsNotNull(syncResult.Value, "SyncWorldCustomizationResponse must not be null.");
            Assert.AreEqual(SyncWorldCustomizationStatus.Success, syncResult.Value.Status);
            Assert.IsNotNull(syncResult.Value.Snapshot, "Snapshot must not be null.");

            long revision = syncResult.Value.Snapshot.WorldStateRevision;

            // 3. Positive probe: SelectWorld through Cloud Code
            var selectRequest = new SelectWorldRequest
            {
                ProtocolVersion = WorldCustomizationCloudConstants.ProtocolVersion,
                ClientContentVersion = 1,
                WorldId = "default",
                ExpectedWorldStateRevision = revision
            };

            var selectResult = await gateway.SelectWorldAsync(selectRequest);
            Assert.IsTrue(selectResult.IsSuccess, $"SelectWorld must succeed: {selectResult.ErrorCode}");
            Assert.IsNotNull(selectResult.Value, "SelectWorldResponse must not be null.");
            Assert.IsTrue(
                selectResult.Value.Status == SelectWorldStatus.Selected ||
                selectResult.Value.Status == SelectWorldStatus.AlreadySelected,
                $"Unexpected select status: {selectResult.Value.Status}");

            // 4. Positive probe: Protected read of world_customization_v1 must succeed
            var loadOptions = new LoadOptions(new ProtectedReadAccessClassOptions());
            var loadResult = await CloudSaveService.Instance.Data.Player.LoadAsync(
                new HashSet<string> { WorldCustomizationCloudConstants.ProtectedWorldCustomizationKey },
                loadOptions);

            Assert.IsNotNull(loadResult, "Protected load result must not be null.");
            Assert.IsTrue(
                loadResult.ContainsKey(WorldCustomizationCloudConstants.ProtectedWorldCustomizationKey),
                $"Protected key '{WorldCustomizationCloudConstants.ProtectedWorldCustomizationKey}' must exist.");
            var item = loadResult[WorldCustomizationCloudConstants.ProtectedWorldCustomizationKey];
            Assert.IsNotNull(item?.Value, "Protected item value must not be null.");
            string json = item.Value.GetAsString();
            Assert.IsFalse(string.IsNullOrEmpty(json), "Protected world customization JSON must not be empty.");

            // 5. Positive probe: SubmitGameResult through Cloud Code and verify evaluated revision advancement
            var playerBindings = new PlayerDataModuleBindings();
            var submitRequest = new GeneratedGameCenterContracts.GameResultRequest
            {
                SchemaVersion = 1,
                GameSessionId = Guid.NewGuid().ToString(),
                Score = 150,
                LinesCleared = 3,
                BlocksPlaced = 12,
                BestCombo = 1,
                CompletedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            var submitResponse = await playerBindings.SubmitGameResult(submitRequest);
            Assert.IsNotNull(submitResponse, "SubmitGameResult response must not be null.");
            Assert.IsNotNull(submitResponse.UpdatedSnapshot, "SubmitGameResult updated snapshot must not be null.");
            long gameCenterRevision = submitResponse.UpdatedSnapshot.Revision;

            // Re-sync world customization and verify EvaluatedGameCenterRevision advances
            var resyncResult = await gateway.SyncWorldCustomizationAsync(syncRequest);
            Assert.IsTrue(resyncResult.IsSuccess, "Re-sync after game result must succeed.");
            Assert.GreaterOrEqual(
                resyncResult.Value.Snapshot.EvaluatedGameCenterRevision,
                gameCenterRevision,
                "EvaluatedGameCenterRevision must advance to at least the submitted game center revision.");
        }
    }
}
