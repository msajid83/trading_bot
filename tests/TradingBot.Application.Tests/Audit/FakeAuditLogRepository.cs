using TradingBot.Application.Persistence;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Audit;

internal sealed class FakeAuditLogRepository : IAuditLogRepository
{
    public AuditChainVerification VerificationToReturn { get; set; } = AuditChainVerification.Valid();

    public Task<AuditEntry> AppendAsync(string entryType, string payload, Instant occurredAtUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not needed by AuditIntegrityMonitorTests.");

    public Task<IReadOnlyList<AuditEntry>> GetAllAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not needed by AuditIntegrityMonitorTests.");

    public Task<AuditChainVerification> VerifyChainIntegrityAsync(CancellationToken cancellationToken) =>
        Task.FromResult(VerificationToReturn);
}
