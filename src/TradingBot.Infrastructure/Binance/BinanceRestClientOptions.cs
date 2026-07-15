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

    /// <summary>How often the user-data stream client re-sends <c>PUT /api/v3/userDataStream</c>
    /// to keep the listen key alive. Binance expires an unrefreshed listen key after 60 minutes;
    /// this must be comfortably under that.</summary>
    public required TimeSpan ListenKeyKeepAliveInterval { get; init; }

    public static BinanceRestClientOptions Default { get; } = new()
    {
        BaseUrl = "https://api.binance.com",
        WebSocketBaseUrl = "wss://stream.binance.com:9443",
        RequestTimeout = TimeSpan.FromSeconds(10),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(500),
        MaxRetryDelay = TimeSpan.FromSeconds(10),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };

    /// <summary>Binance Spot Testnet — a separate deployment with its own accounts, credentials,
    /// and market data, entirely isolated from <see cref="Default"/>'s production host. Stage 25's
    /// order-execution wiring uses exclusively this instance; no production order-placement
    /// configuration exists anywhere in this codebase, per the master prompt's "do not enable
    /// unrestricted live trading" rule.</summary>
    public static BinanceRestClientOptions Testnet { get; } = new()
    {
        BaseUrl = "https://testnet.binance.vision",
        WebSocketBaseUrl = "wss://testnet.binance.vision",
        RequestTimeout = TimeSpan.FromSeconds(10),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(500),
        MaxRetryDelay = TimeSpan.FromSeconds(10),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };

    /// <summary>Binance USDS-M Futures Testnet — stage 38's foundation for the objective's
    /// "Futures Testnet adapters," entirely separate from <see cref="Testnet"/>'s Spot Testnet
    /// (different host, different accounts, different credential pair). Like <see cref="Testnet"/>,
    /// no production/mainnet futures configuration exists anywhere in this codebase, per the master
    /// prompt's "futures remain disabled until separately approved" rule.</summary>
    public static BinanceRestClientOptions FuturesTestnet { get; } = new()
    {
        BaseUrl = "https://testnet.binancefuture.com",
        WebSocketBaseUrl = "wss://stream.binancefuture.com",
        RequestTimeout = TimeSpan.FromSeconds(10),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(500),
        MaxRetryDelay = TimeSpan.FromSeconds(10),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };
}
