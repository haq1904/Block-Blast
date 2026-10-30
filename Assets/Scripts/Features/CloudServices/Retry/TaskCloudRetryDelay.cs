using System.Threading;
using System.Threading.Tasks;

namespace BlockBlast.Features.CloudServices.Retry
{
    public sealed class TaskCloudRetryDelay : ICloudRetryDelay
    {
        public Task DelayAsync(int milliseconds, CancellationToken cancellationToken = default)
        {
            return Task.Delay(milliseconds, cancellationToken);
        }
    }
}
