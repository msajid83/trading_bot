using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class RelativeStrengthIndexTests
{
    [Fact]
    public void Calculate_StrictlyIncreasingCloses_IsAlways100()
    {
        // No losses anywhere in the window -> the maximal reading, regardless of period.
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m, 4m, 5m, 6m]);

        IReadOnlyList<IndicatorPoint> result = RelativeStrengthIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Value == 100m);
    }

    [Fact]
    public void Calculate_StrictlyDecreasingCloses_IsAlways0()
    {
        List<Candle> candles = CandleFixture.FromCloses([6m, 5m, 4m, 3m, 2m, 1m]);

        IReadOnlyList<IndicatorPoint> result = RelativeStrengthIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Value == 0m);
    }

    [Fact]
    public void Calculate_EqualAverageGainAndLoss_Is50()
    {
        // period=4 keeps the Wilder multiplier (0.25) exact; alternating +1/-1 changes give equal
        // average gain and average loss at the first output point, so RS=1 and RSI=50 exactly.
        List<Candle> candles = CandleFixture.FromCloses([10m, 11m, 10m, 11m, 10m, 11m]);

        IReadOnlyList<IndicatorPoint> result = RelativeStrengthIndex.Calculate(candles, period: 4);

        result.Should().NotBeEmpty();
        result[0].Value.Should().Be(50m);
    }

    [Fact]
    public void Calculate_IsAlwaysWithinTheZeroToHundredBounds()
    {
        List<Candle> candles = CandleFixture.FromCloses([10m, 12m, 9m, 15m, 8m, 20m, 5m, 25m, 3m, 30m]);

        IReadOnlyList<IndicatorPoint> result = RelativeStrengthIndex.Calculate(candles, period: 3);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.Value >= 0m && p.Value <= 100m);
    }

    [Fact]
    public void Calculate_WithFewerThanTwoCandles_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m]);

        IReadOnlyList<IndicatorPoint> result = RelativeStrengthIndex.Calculate(candles, period: 14);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => RelativeStrengthIndex.Calculate(null!, period: 14);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => RelativeStrengthIndex.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
