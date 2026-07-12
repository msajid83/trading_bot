using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>A rolling 24-hour statistics snapshot from Binance's
/// <c>&lt;symbol&gt;@ticker</c> stream.</summary>
public sealed record TickerEvent : MarketDataEvent
{
    private TickerEvent(
        Symbol symbol, Instant eventTimeUtc, decimal priceChange, decimal priceChangePercent, decimal weightedAveragePrice,
        decimal lastPrice, decimal openPrice, decimal highPrice, decimal lowPrice, decimal baseVolume, decimal quoteVolume,
        Instant statisticsOpenTimeUtc, Instant statisticsCloseTimeUtc, long tradeCount)
        : base(symbol, eventTimeUtc)
    {
        PriceChange = priceChange;
        PriceChangePercent = priceChangePercent;
        WeightedAveragePrice = weightedAveragePrice;
        LastPrice = lastPrice;
        OpenPrice = openPrice;
        HighPrice = highPrice;
        LowPrice = lowPrice;
        BaseVolume = baseVolume;
        QuoteVolume = quoteVolume;
        StatisticsOpenTimeUtc = statisticsOpenTimeUtc;
        StatisticsCloseTimeUtc = statisticsCloseTimeUtc;
        TradeCount = tradeCount;
    }

    public decimal PriceChange { get; }

    public decimal PriceChangePercent { get; }

    public decimal WeightedAveragePrice { get; }

    public decimal LastPrice { get; }

    public decimal OpenPrice { get; }

    public decimal HighPrice { get; }

    public decimal LowPrice { get; }

    public decimal BaseVolume { get; }

    public decimal QuoteVolume { get; }

    public Instant StatisticsOpenTimeUtc { get; }

    public Instant StatisticsCloseTimeUtc { get; }

    public long TradeCount { get; }

    public static TickerEvent Create(
        Symbol symbol, Instant eventTimeUtc, decimal priceChange, decimal priceChangePercent, decimal weightedAveragePrice,
        decimal lastPrice, decimal openPrice, decimal highPrice, decimal lowPrice, decimal baseVolume, decimal quoteVolume,
        Instant statisticsOpenTimeUtc, Instant statisticsCloseTimeUtc, long tradeCount)
    {
        Guard.AgainstNegativeOrZero(lastPrice, nameof(lastPrice));
        Guard.AgainstNegative(baseVolume, nameof(baseVolume));
        Guard.AgainstNegative(quoteVolume, nameof(quoteVolume));

        if (tradeCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tradeCount), tradeCount, "Value must not be negative.");
        }

        return new TickerEvent(
            symbol, eventTimeUtc, priceChange, priceChangePercent, weightedAveragePrice, lastPrice, openPrice,
            highPrice, lowPrice, baseVolume, quoteVolume, statisticsOpenTimeUtc, statisticsCloseTimeUtc, tradeCount);
    }
}
