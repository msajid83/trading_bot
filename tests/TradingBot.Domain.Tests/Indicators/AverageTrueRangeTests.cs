using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class AverageTrueRangeTests
{
    [Fact]
    public void Calculate_ConstantRangeCandles_EqualsThatConstantRange()
    {
        // Every candle has the same 4-point high-low range and closes exactly mid-range, so every
        // bar's true range is identically 4 and ATR must equal 4 once warmed up, regardless of
        // period.
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 8m, 10m, 6m, 8m),
            CandleFixture.MakeCandle(1, 8m, 10m, 6m, 8m),
            CandleFixture.MakeCandle(2, 8m, 10m, 6m, 8m),
            CandleFixture.MakeCandle(3, 8m, 10m, 6m, 8m),
        ];

        IReadOnlyList<IndicatorPoint> result = AverageTrueRange.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Value == 4m);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<IndicatorPoint> result = AverageTrueRange.Calculate(candles, period: 14);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => AverageTrueRange.Calculate(null!, period: 14);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => AverageTrueRange.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
