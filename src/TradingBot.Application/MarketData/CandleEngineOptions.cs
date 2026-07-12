namespace TradingBot.Application.MarketData;

/// <summary>Strongly typed, validated tuning parameters for <see cref="CandleEngine"/> — retention,
/// warm-up depth, quarantine sensitivity, and backpressure buffer size. Behavioral/business
/// tuning, not exchange-connectivity configuration, so unlike <c>Infrastructure.Binance.
/// BinanceRestClientOptions</c> this lives in Application, alongside the engine itself.</summary>
public sealed class CandleEngineOptions
{
    /// <summary>How many already-closed historical candles to fetch per series during warm-up.</summary>
    public required int WarmUpCandleCount { get; init; }

    /// <summary>How many closed candles each series retains before evicting the oldest.</summary>
    public required int MaxRetainedCandlesPerSeries { get; init; }

    /// <summary>Consecutive trade-application failures (e.g. out-of-order trades) before a
    /// symbol is quarantined.</summary>
    public required int MaxConsecutiveFailuresBeforeQuarantine { get; init; }

    /// <summary>Capacity of the bounded backpressure buffer between the raw upstream trade
    /// stream and candle-building; once full, the oldest buffered trade is dropped rather than
    /// blocking the upstream WebSocket read loop.</summary>
    public required int BackpressureBufferCapacity { get; init; }

    public static CandleEngineOptions Default { get; } = new()
    {
        WarmUpCandleCount = 100,
        MaxRetainedCandlesPerSeries = 500,
        MaxConsecutiveFailuresBeforeQuarantine = 5,
        BackpressureBufferCapacity = 10_000,
    };
}
