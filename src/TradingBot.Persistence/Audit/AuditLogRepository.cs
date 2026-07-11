using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TradingBot.Application.Persistence;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Persistence.Audit;

/// <summary>
/// EF Core/SQLite-backed <see cref="IAuditLogRepository"/>. Uses
/// <see cref="IDbContextFactory{TContext}"/> rather than an injected long-lived
/// <see cref="TradingBotDbContext"/> — the recommended pattern for a Worker Service, since
/// <see cref="DbContext"/> is not thread-safe and this repository is a singleton shared by
/// every hosted service that wants to write an audit entry. Each call gets its own short-lived
/// context instead of requiring external synchronization around a shared one.
/// </summary>
/// <remarks>
/// <see cref="AppendAsync"/> wraps its read-the-tail-then-insert in a database transaction:
/// without one, two concurrent appends could both read the same "current last entry", both
/// compute the same next sequence number and the same previous-hash link, and the second insert
/// would violate the primary key rather than silently corrupt the chain. This is the same class
/// of race the fix in stage 02's <c>Order.RecordFill</c> (ADR 0003) guards against, applied to
/// durable storage instead of an in-memory lock; a caller that loses the race gets an exception
/// and can retry, rather than the chain silently accepting two entries claiming the same link.
/// </remarks>
public sealed class AuditLogRepository(IDbContextFactory<TradingBotDbContext> contextFactory) : IAuditLogRepository
{
    public async Task<AuditEntry> AppendAsync(string entryType, string payload, Instant occurredAtUtc, CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using IDbContextTransaction transaction = await context.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        AuditLogEntryRow? tailRow = await context.AuditLogEntries
            .OrderByDescending(e => e.SequenceNumber)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        AuditEntry entry = tailRow is null
            ? AuditEntry.CreateFirst(entryType, payload, occurredAtUtc)
            : AuditEntry.CreateNext(ToDomain(tailRow), entryType, payload, occurredAtUtc);

        context.AuditLogEntries.Add(ToRow(entry));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return entry;
    }

    public async Task<IReadOnlyList<AuditEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        List<AuditLogEntryRow> rows = await context.AuditLogEntries
            .AsNoTracking()
            .OrderBy(e => e.SequenceNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows.Select(ToDomain)];
    }

    public async Task<AuditChainVerification> VerifyChainIntegrityAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<AuditEntry> entries = await GetAllAsync(cancellationToken).ConfigureAwait(false);
        return AuditChainHasher.VerifyChain(entries);
    }

    private static AuditEntry ToDomain(AuditLogEntryRow row) => AuditEntry.Reconstitute(
        row.SequenceNumber,
        row.EntryType,
        row.Payload,
        Instant.FromUtc(row.OccurredAtUtc),
        row.PreviousEntryHash,
        row.EntryHash);

    private static AuditLogEntryRow ToRow(AuditEntry entry) => new()
    {
        SequenceNumber = entry.SequenceNumber,
        EntryType = entry.EntryType,
        Payload = entry.Payload,
        OccurredAtUtc = entry.OccurredAtUtc.Value,
        PreviousEntryHash = entry.PreviousEntryHash,
        EntryHash = entry.EntryHash,
    };
}
