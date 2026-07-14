using TradingBot.Application.Diagnostics;
using TradingBot.Application.Security;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Runs <see cref="LiveTradingAutoRevocationMonitor.CheckAsync"/> on a short, frequent interval —
/// unlike <see cref="AuditIntegrityMonitorHostedService"/>'s 30-minute audit-chain scan, a tripped
/// circuit breaker or emergency stop must not leave live-trading authority standing for anywhere
/// near that long, so this polls every 5 seconds for the lifetime of the Service.
/// </summary>
public sealed partial class LiveTradingAutoRevocationMonitorHostedService(
    LiveTradingAutoRevocationMonitor monitor,
    TimeProvider timeProvider,
    ILogger<LiveTradingAutoRevocationMonitorHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using IDisposable scope = correlationIdAccessor.Push(CorrelationId.New());
            Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

            bool revoked = await monitor.CheckAsync(now, stoppingToken).ConfigureAwait(false);

            if (revoked)
            {
                LogRevoked(logger);
            }

            await Task.Delay(CheckInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Live-trading unlock automatically revoked due to a safety-state trip.")]
    private static partial void LogRevoked(ILogger logger);
}
