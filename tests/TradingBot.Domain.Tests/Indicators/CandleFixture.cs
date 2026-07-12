using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Indicators;

/// <summary>Shared candle-building helpers for indicator tests — every indicator calculator needs
/// a synthetic candle series, so this exists once rather than duplicated across 11 test
/// files.</summary>
internal static class CandleFixture
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly KlineInterval OneMinute = KlineInterval.OneMinute;

    public static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    public static Candle MakeCandle(int minute, decimal open, decimal high, decimal low, decimal close, decimal volume = 1m) =>
        Candle.Create(BtcUsdt, OneMinute, At(minute), At(minute + 1), open, high, low, close, volume, close * volume, tradeCount: 1, isClosed: true);

    /// <summary>A flat-range candle series (open=high=low=close) for indicators that only care
    /// about closing price.</summary>
    public static List<Candle> FromCloses(IReadOnlyList<decimal> closes) =>
        [.. closes.Select((c, i) => MakeCandle(i, c, c, c, c))];

    public static List<Candle> FromClosesWithVolume(IReadOnlyList<(decimal Close, decimal Volume)> bars) =>
        [.. bars.Select((b, i) => MakeCandle(i, b.Close, b.Close, b.Close, b.Close, b.Volume))];
}
