using Microsoft.EntityFrameworkCore;
using TradingBot.Application.Persistence;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;

namespace TradingBot.Persistence.StartupMarkers;

/// <summary>EF Core/SQLite-backed <see cref="IStartupMarkerRepository"/>, replacing the
/// file-based store from stage 05 (ADR 0005/0006's promised storage-medium migration).</summary>
public sealed class StartupMarkerRepository(IDbContextFactory<TradingBotDbContext> contextFactory) : IStartupMarkerRepository
{
    public async Task<StartupMarker> AppendAsync(StartupMarker marker, CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        context.StartupMarkers.Add(ToRow(marker));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return marker;
    }

    public async Task UpdateAsync(StartupMarker marker, CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        StartupMarkerRow row = await context.StartupMarkers
            .FirstOrDefaultAsync(r => r.Id == marker.Id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No startup marker row with id {marker.Id} exists to update.");

        row.IsCleanShutdown = marker.IsCleanShutdown;
        row.CleanShutdownAtUtc = marker.CleanShutdownAtUtc?.Value;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<StartupMarker?> GetMostRecentAsync(CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // SQLite's provider cannot translate ORDER BY on a DateTimeOffset column server-side
        // ("SQLite does not support expressions of type 'DateTimeOffset' in ORDER BY clauses");
        // this table holds one row per process start, so loading it fully and sorting in memory
        // is the pragmatic fix rather than adding a second, ordering-only surrogate column.
        List<StartupMarkerRow> rows = await context.StartupMarkers
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        StartupMarkerRow? row = rows.OrderByDescending(r => r.StartedAtUtc).FirstOrDefault();

        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<StartupMarker>> GetRecentAsync(int count, CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Same SQLite ORDER BY DateTimeOffset limitation as GetMostRecentAsync above.
        List<StartupMarkerRow> rows = await context.StartupMarkers
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows.OrderByDescending(r => r.StartedAtUtc).Take(count).Select(ToDomain)];
    }

    private static StartupMarker ToDomain(StartupMarkerRow row) => StartupMarker.Reconstitute(
        row.Id,
        Instant.FromUtc(row.StartedAtUtc),
        row.IsCleanShutdown,
        row.CleanShutdownAtUtc is { } cleanAt ? Instant.FromUtc(cleanAt) : null,
        row.ProcessVersion);

    private static StartupMarkerRow ToRow(StartupMarker marker) => new()
    {
        Id = marker.Id,
        StartedAtUtc = marker.StartedAtUtc.Value,
        IsCleanShutdown = marker.IsCleanShutdown,
        CleanShutdownAtUtc = marker.CleanShutdownAtUtc?.Value,
        ProcessVersion = marker.ProcessVersion,
    };
}
