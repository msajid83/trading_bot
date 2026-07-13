using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Charting;

namespace TradingBot.Desktop.Tests.Charting;

/// <summary>Coverage for <see cref="ChartRenderer"/>. Every expected pixel value is computed once
/// by hand before writing the assertion, following this codebase's established testing philosophy.</summary>
public sealed class ChartRendererTests
{
    private static ChartCandleDto Candle(decimal open, decimal high, decimal low, decimal close) => new()
    {
        OpenTimeUtc = DateTimeOffset.UtcNow, Open = open, High = high, Low = low, Close = close, Volume = 1m,
    };

    // ---- Normal: two candles, hand-verified geometry ----

    [Fact]
    public void BuildCandleShapes_TwoCandles_ComputesExpectedGeometry()
    {
        // Range across both candles: low=90, high=110 -> range=20. Chart 200x100.
        List<ChartCandleDto> candles = [Candle(open: 95m, high: 100m, low: 90m, close: 100m), Candle(open: 100m, high: 110m, low: 95m, close: 105m)];

        IReadOnlyList<CandleShape> shapes = ChartRenderer.BuildCandleShapes(candles, chartWidth: 200, chartHeight: 100);

        shapes.Should().HaveCount(2);

        // Slot width = 200/2 = 100; body width = 100*0.6 = 60; candle 0's X = (100-60)/2 = 20.
        CandleShape first = shapes[0];
        first.X.Should().BeApproximately(20, 0.001);
        first.Width.Should().BeApproximately(60, 0.001);
        first.WickX.Should().BeApproximately(50, 0.001, "center of the 60-wide body starting at X=20");

        // PriceToY(p) = 100 - ((p-90)/20)*100. BodyTop price = max(open,close) = 100 -> Y = 100 - (10/20)*100 = 50.
        // BodyBottom price = min(open,close) = 95 -> Y = 100 - (5/20)*100 = 75.
        first.BodyTop.Should().BeApproximately(50, 0.001);
        first.BodyHeight.Should().BeApproximately(25, 0.001);
        // Wick top (high=100) -> Y=50; wick bottom (low=90) -> Y=100.
        first.WickTop.Should().BeApproximately(50, 0.001);
        first.WickHeight.Should().BeApproximately(50, 0.001);
        first.IsBullish.Should().BeTrue("close (100) >= open (95)");

        // Candle 1's X = 100 + 20 = 120.
        CandleShape second = shapes[1];
        second.X.Should().BeApproximately(120, 0.001);
    }

    // ---- Boundary: a flat series (no price range) does not divide by zero ----

    [Fact]
    public void BuildCandleShapes_FlatSeries_DoesNotDivideByZero()
    {
        List<ChartCandleDto> candles = [Candle(100m, 100m, 100m, 100m)];

        IReadOnlyList<CandleShape> shapes = ChartRenderer.BuildCandleShapes(candles, 200, 100);

        shapes.Should().ContainSingle();
        double.IsFinite(shapes[0].BodyTop).Should().BeTrue();
        double.IsFinite(shapes[0].WickHeight).Should().BeTrue();
    }

    // ---- Boundary: a doji (open == close) still gets a visible 1px body ----

    [Fact]
    public void BuildCandleShapes_Doji_StillHasAVisibleBodyHeight()
    {
        List<ChartCandleDto> candles = [Candle(open: 100m, high: 105m, low: 95m, close: 100m)];

        IReadOnlyList<CandleShape> shapes = ChartRenderer.BuildCandleShapes(candles, 200, 100);

        shapes[0].BodyHeight.Should().BeGreaterThanOrEqualTo(1.0);
    }

    // ---- Boundary/failure: empty input and non-positive dimensions return empty, not throw ----

    [Fact]
    public void BuildCandleShapes_EmptyCandles_ReturnsEmpty()
    {
        IReadOnlyList<CandleShape> shapes = ChartRenderer.BuildCandleShapes([], 200, 100);

        shapes.Should().BeEmpty();
    }

    [Fact]
    public void BuildCandleShapes_NonPositiveDimensions_ReturnsEmpty()
    {
        List<ChartCandleDto> candles = [Candle(100m, 105m, 95m, 100m)];

        ChartRenderer.BuildCandleShapes(candles, 0, 100).Should().BeEmpty();
        ChartRenderer.BuildCandleShapes(candles, 200, -1).Should().BeEmpty();
    }

    [Fact]
    public void BuildCandleShapes_NullCandles_Throws()
    {
        Action act = () => ChartRenderer.BuildCandleShapes(null!, 200, 100);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Recovery: calling twice with the same input produces identical shapes ----

    [Fact]
    public void BuildCandleShapes_CalledTwiceWithSameInput_ProducesEquivalentShapes()
    {
        List<ChartCandleDto> candles = [Candle(95m, 100m, 90m, 100m), Candle(100m, 110m, 95m, 105m)];

        IReadOnlyList<CandleShape> first = ChartRenderer.BuildCandleShapes(candles, 200, 100);
        IReadOnlyList<CandleShape> second = ChartRenderer.BuildCandleShapes(candles, 200, 100);

        first.Should().BeEquivalentTo(second);
    }
}
