namespace TradingBot.Infrastructure.Binance;

/// <summary>Strongly typed, validated configuration for the Binance public REST clients and the
/// resilient request executor they share.</summary>
public sealed class BinanceRestClientOptions
{
    public required string BaseUrl { get; init; }

    public required TimeSpan RequestTimeout { get; init; }

    /// <summary>Total attempts, including the first — 1 means "no retries".</summary>
    public required int MaxAttempts { get; init; }

    public required TimeSpan BaseRetryDelay { get; init; }

    public required TimeSpan MaxRetryDelay { get; init; }

    public static BinanceRestClientOptions Default { get; } = new()
    {
        BaseUrl = "https://api.binance.com",
        RequestTimeout = TimeSpan.FromSeconds(10),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(500),
        MaxRetryDelay = TimeSpan.FromSeconds(10),
    };
}
