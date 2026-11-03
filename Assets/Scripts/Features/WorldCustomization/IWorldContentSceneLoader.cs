using System.Threading;
using System.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.WorldCustomization
{
    public interface IWorldContentSceneLoader
    {
        Task<Scene> LoadAdditiveAsync(string scenePath, CancellationToken cancellationToken = default);
        Task UnloadAsync(Scene scene, CancellationToken cancellationToken = default);
    }
}
