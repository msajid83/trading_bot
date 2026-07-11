namespace TradingBot.Service;

/// <summary>
/// Scaffolding heartbeat for the Windows Service host. Later stages replace this with the
/// real orchestration loop (market data ingestion, strategy evaluation, risk engine, execution).
/// </summary>
public sealed partial class Worker(ILogger<Worker> logger, TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // TimeProvider.GetUtcNow() is a cheap struct read, not an expensive computation;
            // the generated LogHeartbeat method already no-ops internally when Information
            // logging is disabled, so the extra manual IsEnabled guard would be redundant.
#pragma warning disable CA1873
            LogHeartbeat(logger, timeProvider.GetUtcNow());
#pragma warning restore CA1873

            await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker heartbeat at {UtcNow:O}")]
    private static partial void LogHeartbeat(ILogger logger, DateTimeOffset utcNow);
}
