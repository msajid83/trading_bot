using TradingBot.Domain.Bot;

namespace TradingBot.Application.Persistence;

/// <summary>
/// Port for durable <see cref="StartupMarker"/> persistence. Replaces the file-based
/// <c>TradingBot.Infrastructure.Diagnostics.StartupMarkerStore</c> from stage 05 — the storage
/// medium migrates to the audited SQLite database as promised in ADR 0005/0006, while the
/// crash-detection semantics (dirty at startup, clean only at graceful shutdown) are unchanged.
/// Every process start is its own row (append-only), so the full startup/shutdown history of
/// the service is retained, not just the most recent run.
/// </summary>
public interface IStartupMarkerRepository
{
    public Task<StartupMarker> AppendAsync(StartupMarker marker, CancellationToken cancellationToken);

    public Task UpdateAsync(StartupMarker marker, CancellationToken cancellationToken);

    /// <summary><see langword="null"/> if this is the very first run ever recorded.</summary>
    public Task<StartupMarker?> GetMostRecentAsync(CancellationToken cancellationToken);

    /// <summary>The most recent <paramref name="count"/> runs, newest first. Feeds the startup
    /// history shown in a diagnostics bundle; returns fewer than <paramref name="count"/> if the
    /// service has not run that many times yet.</summary>
    public Task<IReadOnlyList<StartupMarker>> GetRecentAsync(int count, CancellationToken cancellationToken);
}
