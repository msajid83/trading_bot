using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class SwingPointDetectorTests
{
    [Fact]
    public void Detect_KnownZigzagSeries_FindsExpectedSwingHighsAndLows()
    {
        List<Candle> candles = CandleFixture.FromCloses([5m, 6m, 7m, 6m, 5m]);

        IReadOnlyList<SwingPoint> result = SwingPointDetector.Detect(candles, lookback: 1);

        result.Should().ContainSingle();
        result[0].Type.Should().Be(SwingPointType.High);
        result[0].Price.Should().Be(7m);
        result[0].Timestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Detect_FlatCandles_FindsNoSwings()
    {
        List<Candle> candles = CandleFixture.FromCloses(Enumerable.Repeat(10m, 8).ToList());

        IReadOnlyList<SwingPoint> result = SwingPointDetector.Detect(candles, lookback: 2);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithInsufficientCandles_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<SwingPoint> result = SwingPointDetector.Detect(candles, lookback: 2);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => SwingPointDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveLookback_Throws(int lookback)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => SwingPointDetector.Detect(candles, lookback);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
