using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class AverageDirectionalIndexTests
{
    [Fact]
    public void Calculate_FlatCandles_EverythingIsZero()
    {
        // High and low never change bar-to-bar -> zero directional movement in either direction.
        List<Candle> candles = Enumerable.Range(0, 10).Select(i => CandleFixture.MakeCandle(i, 9m, 10m, 8m, 9m)).ToList();

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Adx == 0m && p.PlusDi == 0m && p.MinusDi == 0m);
    }

    [Fact]
    public void Calculate_SteadyUptrend_PlusDiDominatesMinusDi()
    {
        List<Candle> candles = Enumerable.Range(0, 12)
            .Select(i => CandleFixture.MakeCandle(i, 9m + i, 10m + i, 8m + i, 9m + i))
            .ToList();

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.PlusDi > p.MinusDi);
    }

    [Fact]
    public void Calculate_SteadyDowntrend_MinusDiDominatesPlusDi()
    {
        List<Candle> candles = Enumerable.Range(0, 12)
            .Select(i => CandleFixture.MakeCandle(i, 21m - i, 22m - i, 20m - i, 21m - i))
            .ToList();

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.MinusDi > p.PlusDi);
    }

    [Fact]
    public void Calculate_ValuesAreAlwaysWithinTheZeroToHundredBounds()
    {
        List<Candle> candles = Enumerable.Range(0, 15)
            .Select(i => CandleFixture.MakeCandle(i, 10m, 10m + (i % 3), 10m - (i % 2), 10m))
            .ToList();

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Adx >= 0m && p.Adx <= 100m && p.PlusDi >= 0m && p.MinusDi >= 0m);
    }

    [Fact]
    public void Calculate_WithFewerThanTwoCandles_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m]);

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 14);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithInsufficientCandlesForTheSecondSmoothingPass_ReturnsEmpty()
    {
        // ADX needs roughly two periods of warm-up (one for +DM/-DM/TR smoothing, one more for
        // smoothing DX itself); a handful of bars isn't enough for either.
        List<Candle> candles = Enumerable.Range(0, 5).Select(i => CandleFixture.MakeCandle(i, 9m + i, 10m + i, 8m + i, 9m + i)).ToList();

        IReadOnlyList<AverageDirectionalIndexPoint> result = AverageDirectionalIndex.Calculate(candles, period: 14);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => AverageDirectionalIndex.Calculate(null!, period: 14);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => AverageDirectionalIndex.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
