using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class ChannelDetectorTests
{
    [Fact]
    public void Detect_ParallelZigzagSwings_FitsTheExpectedAscendingChannel()
    {
        // Swing highs land exactly on the line y=x+9 (indices 1,3,5,7 -> 10,12,14,16); swing lows
        // land exactly on y=x+5 (indices 2,4,6 -> 7,9,11) - both slope 1, perfectly parallel.
        List<Candle> candles = CandleFixture.FromCloses([3m, 10m, 7m, 12m, 9m, 14m, 11m, 16m, 13m]);

        PriceChannel? result = ChannelDetector.Detect(candles, swingLookback: 1);

        result.Should().NotBeNull();
        result!.UpperSlope.Should().Be(1m);
        result.UpperIntercept.Should().Be(9m);
        result.LowerSlope.Should().Be(1m);
        result.LowerIntercept.Should().Be(5m);
        result.Direction.Should().Be(ChannelDirection.Ascending);
        result.UpperValueAtIndex(7).Should().Be(16m);
        result.LowerValueAtIndex(6).Should().Be(11m);
    }

    [Fact]
    public void Detect_NonParallelSwings_ReturnsNull()
    {
        // Swing highs slope 1 (10,12,14,16); swing lows slope 0.5 (6,7,8) - a 50% slope
        // difference relative to the steeper line, far outside the default 15% tolerance.
        List<Candle> candles = CandleFixture.FromCloses([5m, 10m, 6m, 12m, 7m, 14m, 8m, 16m, 9m]);

        PriceChannel? result = ChannelDetector.Detect(candles, swingLookback: 1);

        result.Should().BeNull();
    }

    [Fact]
    public void Detect_FewerThanTwoSwingHighsOrLows_ReturnsNull()
    {
        List<Candle> candles = CandleFixture.FromCloses([5m, 6m, 7m, 6m, 5m]);

        PriceChannel? result = ChannelDetector.Detect(candles, swingLookback: 1);

        result.Should().BeNull();
    }

    [Fact]
    public void Detect_WithEmptyCandles_ReturnsNull()
    {
        PriceChannel? result = ChannelDetector.Detect([]);

        result.Should().BeNull();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => ChannelDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveSwingLookback_Throws(int swingLookback)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => ChannelDetector.Detect(candles, swingLookback);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
