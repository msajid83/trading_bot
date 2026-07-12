namespace TradingBot.Infrastructure.Binance;

/// <summary>Strongly typed, validated configuration for the Binance public REST clients, the
/// resilient request executor, and the public WebSocket market-data client — all share one
/// options type since they're all facets of the same "how do we talk to Binance" configuration.
/// <see cref="BaseRetryDelay"/>/<see cref="MaxRetryDelay"/> drive both REST retry backoff and
/// WebSocket reconnect backoff.</summary>
public sealed class BinanceRestClientOptions
{
    public required string BaseUrl { get; init; }

    public required string WebSocketBaseUrl { get; init; }

    public required TimeSpan RequestTimeout { get; init; }

    /// <summary>Total REST attempts, including the first — 1 means "no retries". Does not bound
    /// WebSocket reconnect attempts, which retry indefinitely until cancelled (a market-data feed
    /// has no natural "give up" point the way a single REST call does).</summary>
    public required int MaxAttempts { get; init; }

    public required TimeSpan BaseRetryDelay { get; init; }

    public required TimeSpan MaxRetryDelay { get; init; }

    public static BinanceRestClientOptions Default { get; } = new()
    {
        BaseUrl = "https://api.binance.com",
        WebSocketBaseUrl = "wss://stream.binance.com:9443",
        RequestTimeout = TimeSpan.FromSeconds(10),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(500),
        MaxRetryDelay = TimeSpan.FromSeconds(10),
    };
}
