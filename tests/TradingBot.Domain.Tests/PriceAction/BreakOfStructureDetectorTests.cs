using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class BreakOfStructureDetectorTests
{
    [Fact]
    public void Detect_CloseAboveAConfirmedSwingHigh_ReportsBullishBreak()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 5m, 5m, 5m, 5m),
            CandleFixture.MakeCandle(1, 5m, 5m, 5m, 5m),
            CandleFixture.MakeCandle(2, 8m, 8m, 8m, 8m), // swing high candidate
            CandleFixture.MakeCandle(3, 5m, 5m, 5m, 5m),
            CandleFixture.MakeCandle(4, 5m, 5m, 5m, 5m), // confirms the swing (index2+lookback2=4)
            CandleFixture.MakeCandle(5, 5m, 5m, 5m, 5m),
            CandleFixture.MakeCandle(6, 9m, 9m, 9m, 9m), // closes above the confirmed level (8)
        ];

        IReadOnlyList<StructureBreak> result = BreakOfStructureDetector.Detect(candles, lookback: 2);

        result.Should().ContainSingle();
        result[0].Direction.Should().Be(BreakOfStructureDirection.Bullish);
        result[0].BrokenLevelPrice.Should().Be(8m);
        result[0].Timestamp.Should().Be(candles[6].CloseTimeUtc);
    }

    [Fact]
    public void Detect_CloseBelowAConfirmedSwingLow_ReportsBearishBreak()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(1, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(2, 3m, 3m, 3m, 3m), // swing low candidate
            CandleFixture.MakeCandle(3, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(4, 10m, 10m, 10m, 10m), // confirms the swing
            CandleFixture.MakeCandle(5, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(6, 10m, 10m, 10m, 1m), // closes below the confirmed level (3)
        ];

        IReadOnlyList<StructureBreak> result = BreakOfStructureDetector.Detect(candles, lookback: 2);

        result.Should().ContainSingle();
        result[0].Direction.Should().Be(BreakOfStructureDirection.Bearish);
        result[0].BrokenLevelPrice.Should().Be(3m);
    }

    [Fact]
    public void Detect_DoesNotUseALevelBeforeItsConfirmationIndex_EvenThoughAnEarlierCloseWouldHaveBrokenIt()
    {
        // The swing low at index2 (price3) only becomes confirmed at index2+lookback=4. Index3's
        // close (2) is below that eventual level and occurs before confirmation - a look-ahead
        // implementation that applied the level starting at the swing's own index would wrongly
        // report a break here. Index3's own High/Low stay well clear of 3 so they don't disturb
        // the swing-low computation itself; only its Close is set low, isolating exactly the bug
        // this test guards against.
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(1, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(2, 3m, 3m, 3m, 3m),   // swing low candidate, price 3
            CandleFixture.MakeCandle(3, 10m, 10m, 10m, 2m), // Close=2 (<3) but before confirmation
            CandleFixture.MakeCandle(4, 10m, 10m, 10m, 10m), // confirms the swing at index4
            CandleFixture.MakeCandle(5, 10m, 10m, 10m, 10m),
            CandleFixture.MakeCandle(6, 10m, 10m, 10m, 10m),
        ];

        IReadOnlyList<StructureBreak> result = BreakOfStructureDetector.Detect(candles, lookback: 2);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => BreakOfStructureDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveLookback_Throws(int lookback)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => BreakOfStructureDetector.Detect(candles, lookback);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
