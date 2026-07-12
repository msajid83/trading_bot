using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Candles;

public sealed class CandleTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly KlineInterval OneMinute = KlineInterval.OneMinute;

    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    private static Candle Valid(decimal open = 100m, decimal high = 110m, decimal low = 90m, decimal close = 105m) =>
        Candle.Create(BtcUsdt, OneMinute, At(0), At(1), open, high, low, close, 10m, 1000m, 5, isClosed: true);

    [Fact]
    public void Create_WithValidValues_PopulatesAllFields()
    {
        Candle candle = Valid();

        candle.Symbol.Should().Be(BtcUsdt);
        candle.Interval.Should().Be(OneMinute);
        candle.Open.Should().Be(100m);
        candle.High.Should().Be(110m);
        candle.Low.Should().Be(90m);
        candle.Close.Should().Be(105m);
        candle.Volume.Should().Be(10m);
        candle.QuoteVolume.Should().Be(1000m);
        candle.TradeCount.Should().Be(5);
        candle.IsClosed.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveOpen_Throws(decimal open)
    {
        Action act = () => Candle.Create(BtcUsdt, OneMinute, At(0), At(1), open, 110m, 90m, 105m, 10m, 1000m, 5, isClosed: true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeVolume_Throws()
    {
        Action act = () => Candle.Create(BtcUsdt, OneMinute, At(0), At(1), 100m, 110m, 90m, 105m, -1m, 1000m, 5, isClosed: true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithCloseTimeBeforeOpenTime_Throws()
    {
        Action act = () => Candle.Create(BtcUsdt, OneMinute, At(1), At(0), 100m, 110m, 90m, 105m, 10m, 1000m, 5, isClosed: true);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithHighLessThanLow_Throws()
    {
        Action act = () => Candle.Create(BtcUsdt, OneMinute, At(0), At(1), 100m, 80m, 90m, 85m, 10m, 1000m, 5, isClosed: true);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNegativeTradeCount_Throws()
    {
        Action act = () => Candle.Create(BtcUsdt, OneMinute, At(0), At(1), 100m, 110m, 90m, 105m, 10m, 1000m, -1, isClosed: true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroVolumeAndTradeCount_Succeeds()
    {
        // A bucket with no trades yet (e.g. seeded from a still-forming exchange bar) is a valid
        // boundary case, not a data-quality failure.
        Candle candle = Candle.Create(BtcUsdt, OneMinute, At(0), At(1), 100m, 100m, 100m, 100m, 0m, 0m, 0, isClosed: false);

        candle.Volume.Should().Be(0m);
        candle.TradeCount.Should().Be(0);
    }
}
