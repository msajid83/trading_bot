using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Runs <see cref="ClockJumpMonitor.CheckAsync"/> on the same roughly-one-second cadence
/// <see cref="Worker"/>'s own heartbeat already ticks at — a clock jump is exactly the kind of
/// thing worth noticing between one heartbeat and the next, not something to defer to a
/// 30-minute-interval check the way <see cref="AuditIntegrityMonitorHostedService"/>'s
/// once-per-restart-worthy audit-chain scan can afford to.
/// </summary>
public sealed partial class ClockJumpMonitorHostedService(
    ClockJumpMonitor clockJumpMonitor,
    TimeProvider timeProvider,
    ILogger<ClockJumpMonitorHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using IDisposable scope = correlationIdAccessor.Push(CorrelationId.New());
            Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

            ClockJumpFinding? finding = await clockJumpMonitor.CheckAsync(now, stoppingToken).ConfigureAwait(false);

            if (finding is not null)
            {
                LogClockJump(logger, finding.Direction, finding.Delta);
            }

            await Task.Delay(TickInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "System clock jump detected: {Direction} by {Delta}.")]
    private static partial void LogClockJump(ILogger logger, ClockJumpDirection direction, TimeSpan delta);
}
