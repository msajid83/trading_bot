using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Bot;

/// <summary>
/// A crash-detection marker: written "dirty" the moment a process starts, then updated to
/// "clean" only if that same process reaches a graceful shutdown. Reading back a marker from
/// the *previous* run and finding it still dirty means that run crashed, was killed, or lost
/// power before it could shut down cleanly — the "restart cannot abandon unresolved exposure"
/// principle from docs_governance/03_Architecture_Principles.md starts with detecting that this
/// happened. This stage only detects and reports it (via
/// <see cref="DetermineIfPreviousShutdownWasUnclean"/>); acting on it (reconciling positions
/// and orders against the exchange) is stage 27.
/// </summary>
public sealed record StartupMarker
{
    private StartupMarker(Guid id, Instant startedAtUtc, bool isCleanShutdown, Instant? cleanShutdownAtUtc, string processVersion)
    {
        Id = id;
        StartedAtUtc = startedAtUtc;
        IsCleanShutdown = isCleanShutdown;
        CleanShutdownAtUtc = cleanShutdownAtUtc;
        ProcessVersion = processVersion;
    }

    /// <summary>Stable identity for this one process run, so a repository's update-at-shutdown
    /// call can unambiguously target the same row the startup-time insert created — a marker
    /// carries no other field guaranteed unique enough to key on (two runs could in principle
    /// start within the same clock tick).</summary>
    public Guid Id { get; }

    public Instant StartedAtUtc { get; }

    /// <summary><see langword="false"/> from the moment this marker is written at startup until
    /// <see cref="WithCleanShutdown"/> produces the updated record at graceful shutdown.</summary>
    public bool IsCleanShutdown { get; }

    public Instant? CleanShutdownAtUtc { get; }

    /// <summary>Informational only (diagnostics) — not used in the clean/unclean determination.</summary>
    public string ProcessVersion { get; }

    public static StartupMarker CreateForStartup(Instant startedAtUtc, string processVersion)
    {
        Guard.AgainstNullOrWhiteSpace(processVersion, nameof(processVersion));
        return new StartupMarker(Guid.NewGuid(), startedAtUtc, isCleanShutdown: false, cleanShutdownAtUtc: null, processVersion);
    }

    /// <summary>Produces the updated marker to persist at graceful shutdown. Does not mutate
    /// this instance — <see cref="StartupMarker"/> is immutable, like every other domain
    /// snapshot type.</summary>
    public StartupMarker WithCleanShutdown(Instant occurredAtUtc) =>
        new(Id, StartedAtUtc, isCleanShutdown: true, cleanShutdownAtUtc: occurredAtUtc, ProcessVersion);

    /// <summary>
    /// Given the marker loaded from the previous run (or <see langword="null"/> if none exists —
    /// e.g. the very first run ever, which is not a crash), decides whether that previous run
    /// failed to shut down cleanly.
    /// </summary>
    public static bool DetermineIfPreviousShutdownWasUnclean(StartupMarker? previousRun) =>
        previousRun is { IsCleanShutdown: false };

    /// <summary>Reconstructs a marker from already-persisted data (used when loading from
    /// storage), preserving its original identity.</summary>
    public static StartupMarker Reconstitute(
        Guid id, Instant startedAtUtc, bool isCleanShutdown, Instant? cleanShutdownAtUtc, string processVersion)
    {
        Guard.AgainstNullOrWhiteSpace(processVersion, nameof(processVersion));
        return new StartupMarker(id, startedAtUtc, isCleanShutdown, cleanShutdownAtUtc, processVersion);
    }
}
