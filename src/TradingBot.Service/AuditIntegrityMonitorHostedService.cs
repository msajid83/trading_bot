using TradingBot.Application.Audit;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Runs <see cref="AuditIntegrityMonitor.CheckAsync"/> on a fixed interval for the lifetime of the
/// Service — the anti-tamper policy's live trigger, the same "periodic background loop" shape
/// <see cref="Worker"/> already uses for its own heartbeat/resource-sampling tick, applied here to
/// audit-chain verification instead.
/// </summary>
public sealed partial class AuditIntegrityMonitorHostedService(
    AuditIntegrityMonitor auditIntegrityMonitor,
    TimeProvider timeProvider,
    ILogger<AuditIntegrityMonitorHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using IDisposable scope = correlationIdAccessor.Push(CorrelationId.New());
            Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

            AuditChainVerification verification = await auditIntegrityMonitor.CheckAsync(now, stoppingToken).ConfigureAwait(false);

            if (verification.IsValid)
            {
                LogVerified(logger);
            }
            else
            {
                LogTampered(logger, verification.FirstInvalidSequenceNumber, verification.Reason);
            }

            await Task.Delay(CheckInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Audit chain integrity check passed.")]
    private static partial void LogVerified(ILogger logger);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Audit chain integrity check FAILED at sequence {SequenceNumber}: {Reason}.")]
    private static partial void LogTampered(ILogger logger, long? sequenceNumber, string? reason);
}
