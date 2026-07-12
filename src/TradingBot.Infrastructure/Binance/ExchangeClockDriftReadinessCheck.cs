using TradingBot.Application.Diagnostics;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Compares the local clock against Binance's server time, the first real data source available
/// to measure the "clock drift" pause/halt trigger from
/// docs_governance/09_Operational_Safety_Policy.md. Deliberately calls only the cheap
/// <c>/api/v3/time</c> endpoint (never <c>exchangeInfo</c>) since readiness checks run on every
/// IPC health request.
/// </summary>
public sealed class ExchangeClockDriftReadinessCheck(
    IExchangeTimeClient exchangeTimeClient, double degradedThresholdMilliseconds, double unhealthyThresholdMilliseconds)
    : IReadinessCheck
{
    private const string CheckName = "ExchangeClockDrift";

    public async Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        ExchangeTimeSample sample;

        try
        {
            sample = await exchangeTimeClient.GetServerTimeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ExchangeRequestException ex)
        {
            return ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Unhealthy, $"Could not reach Binance to measure clock drift: {ex.Message}", now);
        }

        double driftMilliseconds = sample.EstimatedDriftMilliseconds;
        double absoluteDrift = Math.Abs(driftMilliseconds);

        ReadinessStatus status = absoluteDrift switch
        {
            _ when absoluteDrift >= unhealthyThresholdMilliseconds => ReadinessStatus.Unhealthy,
            _ when absoluteDrift >= degradedThresholdMilliseconds => ReadinessStatus.Degraded,
            _ => ReadinessStatus.Healthy,
        };

        return ReadinessCheckResult.Create(
            CheckName, status, $"Estimated clock drift: {driftMilliseconds:0.##}ms (local vs. Binance server time).", now);
    }
}
