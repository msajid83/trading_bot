using TradingBot.Domain.Diagnostics;

namespace TradingBot.Application.Diagnostics;

/// <summary>Holds the most recently captured <see cref="ResourceSnapshot"/> so IPC health
/// requests and diagnostics bundles can read the latest sample without triggering a new,
/// synchronous OS-level capture on every request.</summary>
public sealed class ResourceSnapshotTracker
{
    private readonly Lock _lock = new();
    private ResourceSnapshot? _latest;

    public void Update(ResourceSnapshot snapshot)
    {
        lock (_lock)
        {
            _latest = snapshot;
        }
    }

    public ResourceSnapshot? Latest
    {
        get
        {
            lock (_lock)
            {
                return _latest;
            }
        }
    }
}
