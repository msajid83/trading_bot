using TradingBot.Application.Persistence;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

internal sealed class InMemoryAuditLogRepository : IAuditLogRepository
{
    private readonly List<AuditEntry> _entries = [];

    public Task<AuditEntry> AppendAsync(string entryType, string payload, Instant occurredAtUtc, CancellationToken cancellationToken)
    {
        AuditEntry entry = _entries.Count == 0
            ? AuditEntry.CreateFirst(entryType, payload, occurredAtUtc)
            : AuditEntry.CreateNext(_entries[^1], entryType, payload, occurredAtUtc);

        _entries.Add(entry);
        return Task.FromResult(entry);
    }

    public Task<IReadOnlyList<AuditEntry>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditEntry>>([.. _entries]);

    public Task<AuditChainVerification> VerifyChainIntegrityAsync(CancellationToken cancellationToken) =>
        Task.FromResult(AuditChainHasher.VerifyChain(_entries));
}
