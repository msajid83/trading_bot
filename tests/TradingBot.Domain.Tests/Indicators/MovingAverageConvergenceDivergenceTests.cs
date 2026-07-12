using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class MovingAverageConvergenceDivergenceTests
{
    [Fact]
    public void Calculate_HistogramAlwaysEqualsMacdMinusSignal()
    {
        List<Candle> candles = CandleFixture.FromCloses(
            [10m, 12m, 9m, 15m, 8m, 20m, 5m, 25m, 3m, 30m, 2m, 35m, 1m, 40m, 0.5m, 45m]);

        IReadOnlyList<MacdPoint> result = MovingAverageConvergenceDivergence.Calculate(candles, fastPeriod: 3, slowPeriod: 5, signalPeriod: 2);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Histogram == p.Macd - p.Signal);
    }

    [Fact]
    public void Calculate_ConstantClosePrice_MacdLineIsZero()
    {
        // Fast and slow EMA of a perfectly flat series both converge to that same constant, so
        // their difference (the MACD line) is exactly zero, and the signal line (an EMA of zeros)
        // is zero too.
        List<Candle> candles = CandleFixture.FromCloses(Enumerable.Repeat(10m, 20).ToList());

        IReadOnlyList<MacdPoint> result = MovingAverageConvergenceDivergence.Calculate(candles, fastPeriod: 3, slowPeriod: 5, signalPeriod: 2);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Macd == 0m && p.Signal == 0m && p.Histogram == 0m);
    }

    [Fact]
    public void Calculate_WithInsufficientCandlesForTheSlowPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        IReadOnlyList<MacdPoint> result = MovingAverageConvergenceDivergence.Calculate(candles, fastPeriod: 12, slowPeriod: 26, signalPeriod: 9);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => MovingAverageConvergenceDivergence.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, 26, 9)]
    [InlineData(12, 0, 9)]
    [InlineData(12, 26, 0)]
    public void Calculate_WithNonPositivePeriod_Throws(int fastPeriod, int slowPeriod, int signalPeriod)
    {
        List<Candle> candles = CandleFixture.FromCloses(Enumerable.Repeat(1m, 30).ToList());

        Action act = () => MovingAverageConvergenceDivergence.Calculate(candles, fastPeriod, slowPeriod, signalPeriod);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
