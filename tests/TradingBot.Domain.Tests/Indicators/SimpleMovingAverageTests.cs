using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class SimpleMovingAverageTests
{
    [Fact]
    public void Calculate_KnownSeries_ComputesExpectedAverages()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m, 4m, 5m]);

        IReadOnlyList<IndicatorPoint> result = SimpleMovingAverage.Calculate(candles, period: 3);

        result.Should().HaveCount(3);
        result[0].Value.Should().Be(2m);
        result[1].Value.Should().Be(3m);
        result[2].Value.Should().Be(4m);
    }

    [Fact]
    public void Calculate_TimestampsMatchTheCandlesCloseTime()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        IReadOnlyList<IndicatorPoint> result = SimpleMovingAverage.Calculate(candles, period: 3);

        result.Should().ContainSingle();
        result[0].Timestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<IndicatorPoint> result = SimpleMovingAverage.Calculate(candles, period: 3);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithEmptyCandles_ReturnsEmpty()
    {
        IReadOnlyList<IndicatorPoint> result = SimpleMovingAverage.Calculate([], period: 3);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => SimpleMovingAverage.Calculate(null!, period: 3);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => SimpleMovingAverage.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
