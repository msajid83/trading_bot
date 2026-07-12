using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class BreakoutDetectorTests
{
    [Fact]
    public void Detect_SustainedCloseAboveLevel_IsConfirmed()
    {
        List<Candle> candles = CandleFixture.FromCloses([95m, 105m, 106m, 107m, 108m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        result.Should().ContainSingle();
        result[0].Direction.Should().Be(BreakoutDirection.Upward);
        result[0].IsConfirmed.Should().BeTrue();
        result[0].ReversalOrLastConfirmationTimestamp.Should().Be(candles[4].CloseTimeUtc);
    }

    [Fact]
    public void Detect_ReversalWithinTheConfirmationWindow_IsAFalseBreakout()
    {
        // Price crosses up, then reverses back down and stays there. The reversal itself is a
        // legitimate second (downward) crossing in its own right - this test isolates the
        // original upward breakout's own confirmation status, not the total count of events.
        List<Candle> candles = CandleFixture.FromCloses([95m, 105m, 90m, 90m, 90m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        BreakoutSignal upwardBreak = result.Should().ContainSingle(s => s.Direction == BreakoutDirection.Upward).Subject;
        upwardBreak.IsConfirmed.Should().BeFalse();
        upwardBreak.ReversalOrLastConfirmationTimestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Detect_DownwardCrossingThatReverses_IsAFalseBreakout()
    {
        List<Candle> candles = CandleFixture.FromCloses([105m, 95m, 110m, 110m, 110m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        BreakoutSignal downwardBreak = result.Should().ContainSingle(s => s.Direction == BreakoutDirection.Downward).Subject;
        downwardBreak.IsConfirmed.Should().BeFalse();
    }

    [Fact]
    public void Detect_BreakoutNearEndOfSeriesWithNoTrailingData_DefaultsToConfirmed()
    {
        List<Candle> candles = CandleFixture.FromCloses([95m, 105m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        result.Should().ContainSingle();
        result[0].IsConfirmed.Should().BeTrue();
        result[0].ReversalOrLastConfirmationTimestamp.Should().Be(candles[1].CloseTimeUtc);
    }

    [Fact]
    public void Detect_CloseExactlyAtTheLevel_DoesNotCountAsACrossing()
    {
        List<Candle> candles = CandleFixture.FromCloses([95m, 100m, 105m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        result.Should().ContainSingle();
        result[0].Timestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Detect_PriceNeverCrossingTheLevel_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([95m, 96m, 97m]);

        IReadOnlyList<BreakoutSignal> result = BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: 3);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => BreakoutDetector.Detect(null!, level: 100m);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveConfirmationCandles_Throws(int confirmationCandles)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => BreakoutDetector.Detect(candles, level: 100m, confirmationCandles: confirmationCandles);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
