namespace TradingBot.Infrastructure.Binance;

/// <summary>Shared exponential-backoff-with-jitter calculation, used by both
/// <see cref="ResilientHttpRequestExecutor"/> (REST retry) and
/// <see cref="BinanceMarketDataWebSocketClient"/> (reconnect backoff) so the two independent
/// retry policies compute delays the same way rather than duplicating the formula.</summary>
public static class ExponentialBackoffCalculator
{
    public static TimeSpan ComputeDelay(TimeSpan baseDelay, TimeSpan maxDelay, int attempt)
    {
        double exponential = baseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
        double capped = Math.Min(exponential, maxDelay.TotalMilliseconds);

        // +/-20% jitter so many concurrently-affected callers don't retry in lockstep.
        double jitterFactor = 0.8 + (Random.Shared.NextDouble() * 0.4);
        return TimeSpan.FromMilliseconds(capped * jitterFactor);
    }
}
