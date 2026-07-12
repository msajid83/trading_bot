using TradingBot.Domain.Indicators;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class WilderSmoothingTests
{
    private static IndicatorPoint Point(int minute, decimal value) => new(CandleFixture.At(minute), value);

    [Fact]
    public void Calculate_KnownSeries_ComputesExpectedValues()
    {
        // period=4 -> multiplier 1/4=0.25 exactly, keeping every intermediate value an exact,
        // hand-verifiable decimal.
        List<IndicatorPoint> series = [Point(0, 1m), Point(1, 2m), Point(2, 3m), Point(3, 4m), Point(4, 5m), Point(5, 6m), Point(6, 7m)];

        IReadOnlyList<IndicatorPoint> result = WilderSmoothing.Calculate(series, period: 4);

        result.Should().HaveCount(4);
        result[0].Value.Should().Be(2.5m);       // seed: simple average of 1,2,3,4
        result[1].Value.Should().Be(3.125m);     // (5-2.5)*0.25+2.5
        result[2].Value.Should().Be(3.84375m);   // (6-3.125)*0.25+3.125
        result[3].Value.Should().Be(4.6328125m); // (7-3.84375)*0.25+3.84375
    }

    [Fact]
    public void Calculate_SeedTimestampMatchesThePeriodthValue()
    {
        List<IndicatorPoint> series = [Point(0, 1m), Point(1, 2m), Point(2, 3m)];

        IReadOnlyList<IndicatorPoint> result = WilderSmoothing.Calculate(series, period: 3);

        result.Should().ContainSingle();
        result[0].Timestamp.Should().Be(series[2].Timestamp);
    }

    [Fact]
    public void Calculate_WithFewerValuesThanPeriod_ReturnsEmpty()
    {
        List<IndicatorPoint> series = [Point(0, 1m), Point(1, 2m)];

        IReadOnlyList<IndicatorPoint> result = WilderSmoothing.Calculate(series, period: 3);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullSeries_Throws()
    {
        Action act = () => WilderSmoothing.Calculate(null!, period: 3);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<IndicatorPoint> series = [Point(0, 1m), Point(1, 2m), Point(2, 3m)];

        Action act = () => WilderSmoothing.Calculate(series, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
