using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Candles;

/// <summary>
/// An immutable OHLCV snapshot for one symbol/interval bucket — either a completed bar or a
/// point-in-time view of one still being built by <see cref="CandleSeries"/>. Distinct from
/// <c>MarketData.KlineEvent</c> (a raw parsed Binance kline-stream message): a <see cref="Candle"/>
/// is this platform's own aggregate, built from trades for any configured timeframe, not
/// necessarily 1:1 with what Binance happens to stream for that interval.
/// </summary>
public sealed record Candle
{
    private Candle(
        Symbol symbol, KlineInterval interval, Instant openTimeUtc, Instant closeTimeUtc,
        decimal open, decimal high, decimal low, decimal close, decimal volume, decimal quoteVolume,
        long tradeCount, bool isClosed)
    {
        Symbol = symbol;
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

    public Symbol Symbol { get; }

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

    public static Candle Create(
        Symbol symbol, KlineInterval interval, Instant openTimeUtc, Instant closeTimeUtc,
        decimal open, decimal high, decimal low, decimal close, decimal volume, decimal quoteVolume,
        long tradeCount, bool isClosed)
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

        if (tradeCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tradeCount), tradeCount, "Value must not be negative.");
        }

        return new Candle(symbol, interval, openTimeUtc, closeTimeUtc, open, high, low, close, volume, quoteVolume, tradeCount, isClosed);
    }
}
