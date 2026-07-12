using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class ChartPatternDetectorTests
{
    [Fact]
    public void Detect_DoubleTopShape_ConfirmsOnceCloseBreaksTheNeckline()
    {
        List<Candle> candles = CandleFixture.FromCloses([5m, 10m, 6m, 10m, 5m]);

        IReadOnlyList<ChartPatternMatch> result = ChartPatternDetector.Detect(candles, swingLookback: 1);

        ChartPatternMatch match = result.Should().ContainSingle(m => m.Kind == ChartPatternKind.DoubleTop).Subject;
        match.NecklinePrice.Should().Be(6m);
        match.ConfirmedAtUtc.Should().Be(candles[4].CloseTimeUtc);
    }

    [Fact]
    public void Detect_DoubleBottomShape_ConfirmsOnceCloseBreaksTheNeckline()
    {
        List<Candle> candles = CandleFixture.FromCloses([15m, 6m, 12m, 6m, 15m]);

        IReadOnlyList<ChartPatternMatch> result = ChartPatternDetector.Detect(candles, swingLookback: 1);

        ChartPatternMatch match = result.Should().ContainSingle(m => m.Kind == ChartPatternKind.DoubleBottom).Subject;
        match.NecklinePrice.Should().Be(12m);
        match.ConfirmedAtUtc.Should().Be(candles[4].CloseTimeUtc);
    }

    [Fact]
    public void Detect_HeadAndShouldersShape_ConfirmsOnceCloseBreaksTheNeckline()
    {
        List<Candle> candles = CandleFixture.FromCloses([5m, 10m, 6m, 14m, 6m, 10m, 4m]);

        IReadOnlyList<ChartPatternMatch> result = ChartPatternDetector.Detect(candles, swingLookback: 1);

        ChartPatternMatch match = result.Should().ContainSingle(m => m.Kind == ChartPatternKind.HeadAndShoulders).Subject;
        match.NecklinePrice.Should().Be(6m);
        match.ConfirmedAtUtc.Should().Be(candles[6].CloseTimeUtc);
        match.ConstituentSwings.Should().HaveCount(5);
    }

    [Fact]
    public void Detect_ShapeWithoutANecklineBreak_IsUnconfirmed()
    {
        // Same double-top shape, but the final candle closes above the neckline instead of below.
        List<Candle> candles = CandleFixture.FromCloses([5m, 10m, 6m, 10m, 8m]);

        IReadOnlyList<ChartPatternMatch> result = ChartPatternDetector.Detect(candles, swingLookback: 1);

        ChartPatternMatch match = result.Should().ContainSingle(m => m.Kind == ChartPatternKind.DoubleTop).Subject;
        match.ConfirmedAtUtc.Should().BeNull();
    }

    [Fact]
    public void Detect_WithEmptyCandles_ReturnsEmpty()
    {
        IReadOnlyList<ChartPatternMatch> result = ChartPatternDetector.Detect([]);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => ChartPatternDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveSwingLookback_Throws(int swingLookback)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => ChartPatternDetector.Detect(candles, swingLookback);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
