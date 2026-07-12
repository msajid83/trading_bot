using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class ExponentialMovingAverageTests
{
    [Fact]
    public void Calculate_KnownLinearSeries_ComputesExpectedValues()
    {
        // period=3 -> multiplier 2/(3+1)=0.5 exactly, so a linear input keeps every intermediate
        // value an exact decimal (no repeating fractions) and hand-verifiable.
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m, 4m, 5m]);

        IReadOnlyList<IndicatorPoint> result = ExponentialMovingAverage.Calculate(candles, period: 3);

        result.Should().HaveCount(3);
        result[0].Value.Should().Be(2m); // seed: simple average of 1,2,3
        result[1].Value.Should().Be(3m); // (4-2)*0.5+2
        result[2].Value.Should().Be(4m); // (5-3)*0.5+3
    }

    [Fact]
    public void Calculate_SeedTimestampMatchesThePeriodthCandle()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        IReadOnlyList<IndicatorPoint> result = ExponentialMovingAverage.Calculate(candles, period: 3);

        result.Should().ContainSingle();
        result[0].Timestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<IndicatorPoint> result = ExponentialMovingAverage.Calculate(candles, period: 3);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => ExponentialMovingAverage.Calculate(null!, period: 3);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => ExponentialMovingAverage.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
