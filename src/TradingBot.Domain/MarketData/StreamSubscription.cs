using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>One requested market-data stream: a symbol plus which kind of stream, with the kline
/// interval required only when <see cref="Kind"/> is <see cref="MarketDataStreamKind.Kline"/>.
/// Translating this into Binance's wire stream-name format (e.g. <c>btcusdt@kline_1m</c>) is an
/// Infrastructure concern — this type carries no exchange-specific string formatting.</summary>
public sealed record StreamSubscription
{
    private StreamSubscription(Symbol symbol, MarketDataStreamKind kind, KlineInterval? klineInterval)
    {
        Symbol = symbol;
        Kind = kind;
        KlineInterval = klineInterval;
    }

    public Symbol Symbol { get; }

    public MarketDataStreamKind Kind { get; }

    /// <summary>Non-null if and only if <see cref="Kind"/> is
    /// <see cref="MarketDataStreamKind.Kline"/>.</summary>
    public KlineInterval? KlineInterval { get; }

    public static StreamSubscription Create(Symbol symbol, MarketDataStreamKind kind)
    {
        if (kind == MarketDataStreamKind.Kline)
        {
            throw new ArgumentException(
                $"{MarketDataStreamKind.Kline} subscriptions require a kline interval; use the other {nameof(Create)} overload.",
                nameof(kind));
        }

        return new StreamSubscription(symbol, kind, klineInterval: null);
    }

    public static StreamSubscription Create(Symbol symbol, KlineInterval klineInterval) =>
        new(symbol, MarketDataStreamKind.Kline, klineInterval);
}
