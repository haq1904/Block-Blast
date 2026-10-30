using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.WorldCustomization;

namespace BlockBlast.Features.Lobby.WorldCustomization
{
    /// <summary>
    /// Sole owner of applying authoritative server / cached world selections into IWorldService.
    /// Serializes world swaps via SemaphoreSlim and prevents redundant apply cycles.
    /// </summary>
    public sealed class WorldCustomizationSelectionApplier : IDisposable
    {
        private readonly IWorldService _worldService;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private string _lastAppliedWorldId;

        public string LastAppliedWorldId => _lastAppliedWorldId;

        public WorldCustomizationSelectionApplier(IWorldService worldService)
        {
            _worldService = worldService ?? throw new ArgumentNullException(nameof(worldService));
            _lastAppliedWorldId = _worldService.SelectedWorldId;
        }

        public async Task<bool> ApplySelectionAsync(string targetWorldId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(targetWorldId))
            {
                return false;
            }

            await _gate.WaitAsync(cancellationToken);
            try
            {
                if (string.Equals(_lastAppliedWorldId, targetWorldId, StringComparison.Ordinal) &&
                    string.Equals(_worldService.SelectedWorldId, targetWorldId, StringComparison.Ordinal))
                {
                    return true;
                }

                var result = await _worldService.ChangeWorldAsync(targetWorldId, cancellationToken);
                if (result.IsSuccess)
                {
                    _lastAppliedWorldId = targetWorldId;
                    return true;
                }

                return false;
            }
            finally
            {
                _gate.Release();
            }
        }

        public void Reset()
        {
            _lastAppliedWorldId = null;
        }

        public void Dispose()
        {
            _gate?.Dispose();
        }
    }
}
