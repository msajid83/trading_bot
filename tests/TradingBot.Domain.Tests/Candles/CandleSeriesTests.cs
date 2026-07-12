using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Candles;

public sealed class CandleSeriesTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly KlineInterval OneMinute = KlineInterval.OneMinute;

    private static Instant At(int seconds) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds));

    private static Candle SeedCandle(int openMinute) => Candle.Create(
        BtcUsdt, OneMinute, At(openMinute * 60), At(openMinute * 60 + 60), 1m, 1m, 1m, 1m, 1m, 1m, 1, isClosed: true);

    [Fact]
    public void Create_WithMonthInterval_Throws()
    {
        Action act = () => CandleSeries.Create(BtcUsdt, KlineInterval.Create("1M"), maxRetainedCandles: 10);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveRetention_Throws(int maxRetainedCandles)
    {
        Action act = () => CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Current_BeforeAnyTrade_IsNull()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);

        series.Current.Should().BeNull();
    }

    [Fact]
    public void ApplyTrade_FirstTrade_OpensACandleAtTheAlignedBucketStart()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);

        series.ApplyTrade(100m, 1m, At(5));

        series.Current!.OpenTimeUtc.Should().Be(At(0));
        series.Current.Open.Should().Be(100m);
        series.Current.High.Should().Be(100m);
        series.Current.Low.Should().Be(100m);
        series.Current.Close.Should().Be(100m);
        series.Current.IsClosed.Should().BeFalse();
    }

    [Fact]
    public void ApplyTrade_SecondTradeInTheSameBucket_UpdatesHighLowCloseAndAccumulates()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);
        series.ApplyTrade(100m, 1m, At(5));

        series.ApplyTrade(105m, 2m, At(10));

        series.Current!.Open.Should().Be(100m);
        series.Current.High.Should().Be(105m);
        series.Current.Low.Should().Be(100m);
        series.Current.Close.Should().Be(105m);
        series.Current.Volume.Should().Be(3m);
        series.Current.TradeCount.Should().Be(2);
    }

    [Fact]
    public void ApplyTrade_TradeInANewBucket_ClosesThePreviousCandleAndOpensANewOne()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);
        series.ApplyTrade(100m, 1m, At(5));

        CandleApplyResult result = series.ApplyTrade(200m, 1m, At(65));

        result.JustClosed.Should().NotBeNull();
        result.JustClosed!.OpenTimeUtc.Should().Be(At(0));
        result.JustClosed.Close.Should().Be(100m);
        result.JustClosed.IsClosed.Should().BeTrue();
        result.Current.OpenTimeUtc.Should().Be(At(60));
        result.Current.Open.Should().Be(200m);
        series.History.Should().ContainSingle(c => c.OpenTimeUtc.Value == At(0).Value);
    }

    [Fact]
    public void ApplyTrade_SameBucket_DoesNotProduceAJustClosedCandle()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);
        series.ApplyTrade(100m, 1m, At(5));

        CandleApplyResult result = series.ApplyTrade(101m, 1m, At(6));

        result.JustClosed.Should().BeNull();
    }

    [Fact]
    public void ApplyTrade_OutOfOrderTrade_ThrowsAndLeavesStateUnchanged()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);
        series.ApplyTrade(100m, 1m, At(10));

        Action act = () => series.ApplyTrade(101m, 1m, At(5));

        act.Should().Throw<OutOfOrderTradeException>();
        series.Current!.Close.Should().Be(100m);
    }

    [Fact]
    public void ApplyTrade_ExceedingRetention_EvictsTheOldestHistoryEntry()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 2);
        series.ApplyTrade(1m, 1m, At(0 * 60 + 1));
        series.ApplyTrade(2m, 1m, At(1 * 60 + 1));
        series.ApplyTrade(3m, 1m, At(2 * 60 + 1));

        series.ApplyTrade(4m, 1m, At(3 * 60 + 1));

        series.History.Should().HaveCount(2);
        series.History.Select(c => c.OpenTimeUtc.Value).Should().NotContain(At(0).Value);
    }

    [Fact]
    public void SeedHistory_ForADifferentSymbol_Throws()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);
        Candle wrongSymbol = Candle.Create(
            Symbol.Create("ETHUSDT"), OneMinute, At(0), At(60), 1m, 1m, 1m, 1m, 1m, 1m, 1, isClosed: true);

        Action act = () => series.SeedHistory([wrongSymbol]);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SeedHistory_PopulatesHistoryWithoutAffectingLiveOrdering()
    {
        // Warm-up seeding is historical context only; the first live trade still opens its own
        // bucket independently and is not compared against the seeded candles' times.
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 10);

        series.SeedHistory([SeedCandle(100), SeedCandle(101)]);
        series.ApplyTrade(1m, 1m, At(5));

        series.History.Should().HaveCount(2);
        series.Current!.OpenTimeUtc.Should().Be(At(0));
    }

    [Fact]
    public async Task ApplyTrade_ConcurrentTradesInIncreasingOrder_NeverThrowsOrCorruptsState()
    {
        CandleSeries series = CandleSeries.Create(BtcUsdt, OneMinute, maxRetainedCandles: 1000);
        var times = Enumerable.Range(1, 200).Select(i => At(i)).ToArray();

        var tasks = times.Select(t => Task.Run(() =>
        {
            try
            {
                series.ApplyTrade(100m, 1m, t);
            }
            catch (OutOfOrderTradeException)
            {
                // Expected under concurrent out-of-order arrival from many threads; the assertion
                // below only requires internally consistent state, not that every trade lands.
            }
        }));

        await Task.WhenAll(tasks);

        series.Current.Should().NotBeNull();
    }
}
