using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.WorldCustomization
{
    /// <summary>
    /// Feature service guaranteeing that the selected world content scene is loaded,
    /// correctly configured, and ready for presentation before the loading screen reveals the scene.
    /// </summary>
    public interface IWorldContentReadinessService
    {
        WorldContentPresentation DesiredPresentation { get; }
        bool IsSelectedContentReady { get; }
        Task EnsureSelectedContentReadyAsync(
            WorldContentPresentation presentation,
            CancellationToken cancellationToken = default);
    }
}
