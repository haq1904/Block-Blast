using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// Service contract for per-world play table fog cover and reveal transitions.
    /// </summary>
    public interface IWorldPlayTransitionVfxService
    {
        bool IsReady { get; }
        bool IsCovered { get; }
        Task CoverTableAsync(CancellationToken cancellationToken = default);
        Task RevealTableAsync(CancellationToken cancellationToken = default);
        void ResetImmediate();
    }
}
