using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Persistence;

/// <summary>Port for the durable, append-only, tamper-evident audit log
/// (<see cref="AuditEntry"/>). The Persistence layer implements this against EF Core/SQLite.</summary>
public interface IAuditLogRepository
{
    /// <summary>
    /// Appends a new entry to the chain, atomically reading the current tail and linking the
    /// new entry to it — the tail-read-then-insert must be one transaction, or two concurrent
    /// appends could both read the same tail and produce two entries claiming the same
    /// sequence number / previous-hash link.
    /// </summary>
    public Task<AuditEntry> AppendAsync(string entryType, string payload, Instant occurredAtUtc, CancellationToken cancellationToken);

    public Task<IReadOnlyList<AuditEntry>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Walks the entire chain, recomputing and comparing every entry's hash and every
    /// link, and reports the first point of failure if any.</summary>
    public Task<AuditChainVerification> VerifyChainIntegrityAsync(CancellationToken cancellationToken);
}
