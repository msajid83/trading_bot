using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>One candlestick update from Binance's <c>&lt;symbol&gt;@kline_&lt;interval&gt;</c>
/// stream. Fires on every price change within the interval, not just once it closes —
/// <see cref="IsClosed"/> (Binance's "x" field) is what distinguishes a final, immutable bar from
/// one still being built.</summary>
public sealed record KlineEvent : MarketDataEvent
{
    private KlineEvent(
        Symbol symbol, Instant eventTimeUtc, KlineInterval interval, Instant openTimeUtc, Instant closeTimeUtc,
        decimal open, decimal high, decimal low, decimal close, decimal volume, decimal quoteVolume, long tradeCount, bool isClosed)
        : base(symbol, eventTimeUtc)
    {
        Interval = interval;
        OpenTimeUtc = openTimeUtc;
        CloseTimeUtc = closeTimeUtc;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
        QuoteVolume = quoteVolume;
        TradeCount = tradeCount;
        IsClosed = isClosed;
    }

    public KlineInterval Interval { get; }

    public Instant OpenTimeUtc { get; }

    public Instant CloseTimeUtc { get; }

    public decimal Open { get; }

    public decimal High { get; }

    public decimal Low { get; }

    public decimal Close { get; }

    public decimal Volume { get; }

    public decimal QuoteVolume { get; }

    public long TradeCount { get; }

    public bool IsClosed { get; }

    public static KlineEvent Create(
        Symbol symbol, Instant eventTimeUtc, KlineInterval interval, Instant openTimeUtc, Instant closeTimeUtc,
        decimal open, decimal high, decimal low, decimal close, decimal volume, decimal quoteVolume, long tradeCount, bool isClosed)
    {
        Guard.AgainstNegativeOrZero(open, nameof(open));
        Guard.AgainstNegativeOrZero(high, nameof(high));
        Guard.AgainstNegativeOrZero(low, nameof(low));
        Guard.AgainstNegativeOrZero(close, nameof(close));
        Guard.AgainstNegative(volume, nameof(volume));
        Guard.AgainstNegative(quoteVolume, nameof(quoteVolume));

        if (closeTimeUtc.Value < openTimeUtc.Value)
        {
            throw new ArgumentException("closeTimeUtc must not be before openTimeUtc.", nameof(closeTimeUtc));
        }

        if (high < low)
        {
            throw new ArgumentException($"high ({high}) must not be less than low ({low}).", nameof(high));
        }

        return new KlineEvent(symbol, eventTimeUtc, interval, openTimeUtc, closeTimeUtc, open, high, low, close, volume, quoteVolume, tradeCount, isClosed);
    }
}
