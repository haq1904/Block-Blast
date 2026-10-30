using Microsoft.Extensions.DependencyInjection;
using CubePuzzle3DPlayerData.Persistence;
using CubePuzzle3DPlayerData.WorldCustomization.Config;
using CubePuzzle3DPlayerData.WorldCustomization.Domain;
using CubePuzzle3DPlayerData.WorldCustomization.Endpoints;
using CubePuzzle3DPlayerData.WorldCustomization.Persistence;
using CubePuzzle3DPlayerData.WorldCustomization.Progress;
using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudCode.Core;

namespace CubePuzzle3DPlayerData;

public class ModuleSetup : ICloudCodeSetup
{
    public void Setup(ICloudCodeConfig config)
    {
        config.AddGameApiClient();
        config.Dependencies.AddSingleton<IPlayerSnapshotStore, CloudSavePlayerSnapshotStore>();

        config.Dependencies.AddSingleton<IWorldCustomizationCatalogProvider, EmbeddedWorldCustomizationCatalogProvider>();
        config.Dependencies.AddSingleton<IPlayerProgressSourceReader, GameCenterProgressSourceReader>();
        config.Dependencies.AddSingleton<IWorldCustomizationStateStore, CloudSaveWorldCustomizationStateStore>();
        config.Dependencies.AddSingleton<IWorldCustomizationClock, SystemWorldCustomizationClock>();
        config.Dependencies.AddTransient<WorldCustomizationModule>();
    }
}
