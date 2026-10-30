using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.CloudServices.Retry
{
    public interface ICloudRetryDelay
    {
        Task DelayAsync(int milliseconds, CancellationToken cancellationToken = default);
    }
}
