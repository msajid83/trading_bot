namespace TradingBot.Contracts.Process;

/// <summary>
/// A named, machine-wide <see cref="Mutex"/> wrapper enforcing "only one of these running at a
/// time" for both the Service and the Desktop shell. Each caller uses a distinct name — the two
/// processes are independently single-instance, not mutually exclusive of each other.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private bool _disposed;

    /// <param name="name">A name unique to the calling application (e.g. "TradingBot.Service"),
    /// distinct from any other caller's name.</param>
    public SingleInstanceGuard(string name)
    {
        // "Global\" makes the mutex visible across Terminal Services sessions, not just within
        // the caller's own session — a second instance started under a different RDP session
        // for the same account must still be detected.
        _mutex = new Mutex(initiallyOwned: true, name: $"Global\\{name}", out bool createdNew);
        IsPrimaryInstance = createdNew;
    }

    /// <summary><see langword="true"/> if this instance is the one that acquired the mutex;
    /// <see langword="false"/> if another instance already holds it and the caller must not
    /// proceed with startup.</summary>
    public bool IsPrimaryInstance { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (IsPrimaryInstance)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _disposed = true;
    }
}
