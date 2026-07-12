using TradingBot.Domain.Candles;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class CandlestickPatternDetectorTests
{
    [Fact]
    public void Detect_DojiShape_ReportsDoji()
    {
        List<Candle> candles = [CandleFixture.MakeCandle(0, 100m, 105m, 95m, 100m)];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().ContainSingle(m => m.Kind == CandlestickPatternKind.Doji && m.Bias == PatternBias.Neutral);
    }

    [Fact]
    public void Detect_HammerShapeAfterDowntrend_ReportsBullishHammer()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 100m, 100m, 100m, 100m),
            CandleFixture.MakeCandle(1, 100m, 100m, 100m, 100m),
            CandleFixture.MakeCandle(2, 100m, 100m, 100m, 100m),
            CandleFixture.MakeCandle(3, 95m, 96m, 80m, 96m), // small body near top, long lower wick, close(96) < prior avg(100)
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles, trendLookback: 3);

        // This candle's small body also happens to satisfy the doji threshold, so it legitimately
        // matches both patterns - only the Hammer match itself is under test here.
        result.Should().ContainSingle(m => m.Kind == CandlestickPatternKind.Hammer)
            .Which.Should().BeEquivalentTo(new CandlestickPatternMatch(candles[3].CloseTimeUtc, CandlestickPatternKind.Hammer, PatternBias.Bullish));
    }

    [Fact]
    public void Detect_SameShapeAfterUptrend_ReportsBearishHangingMan()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 80m, 80m, 80m, 80m),
            CandleFixture.MakeCandle(1, 80m, 80m, 80m, 80m),
            CandleFixture.MakeCandle(2, 80m, 80m, 80m, 80m),
            CandleFixture.MakeCandle(3, 95m, 96m, 80m, 96m), // identical shape, but close(96) > prior avg(80)
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles, trendLookback: 3);

        result.Should().ContainSingle(m => m.Kind == CandlestickPatternKind.HangingMan)
            .Which.Should().BeEquivalentTo(new CandlestickPatternMatch(candles[3].CloseTimeUtc, CandlestickPatternKind.HangingMan, PatternBias.Bearish));
    }

    [Fact]
    public void Detect_BullishEngulfing_ReportsBullishEngulfing()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 100m, 101m, 89m, 90m), // bearish body 100->90
            CandleFixture.MakeCandle(1, 89m, 102m, 88m, 101m), // bullish, engulfs 89..100
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().Contain(m => m.Kind == CandlestickPatternKind.BullishEngulfing && m.Bias == PatternBias.Bullish);
    }

    [Fact]
    public void Detect_BearishEngulfing_ReportsBearishEngulfing()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 90m, 101m, 89m, 100m), // bullish body 90->100
            CandleFixture.MakeCandle(1, 101m, 102m, 88m, 89m), // bearish, engulfs 90..101
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().Contain(m => m.Kind == CandlestickPatternKind.BearishEngulfing && m.Bias == PatternBias.Bearish);
    }

    [Fact]
    public void Detect_BullishHarami_ReportsBullishHarami()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 100m, 101m, 79m, 80m), // bearish, large body
            CandleFixture.MakeCandle(1, 85m, 90m, 84m, 90m),   // small body fully contained within 80..100
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().Contain(m => m.Kind == CandlestickPatternKind.BullishHarami && m.Bias == PatternBias.Bullish);
    }

    [Fact]
    public void Detect_MorningStar_ReportsBullishMorningStar()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 100m, 101m, 79m, 80m), // bearish, large body
            CandleFixture.MakeCandle(1, 79m, 82m, 78m, 80m),   // small body "star"
            CandleFixture.MakeCandle(2, 81m, 96m, 80m, 95m),   // bullish, large body, closes above midpoint (90) of first
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().Contain(m => m.Kind == CandlestickPatternKind.MorningStar && m.Bias == PatternBias.Bullish && m.Timestamp == candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Detect_EveningStar_ReportsBearishEveningStar()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 80m, 101m, 79m, 100m), // bullish, large body
            CandleFixture.MakeCandle(1, 100m, 102m, 98m, 100m), // small body "star"
            CandleFixture.MakeCandle(2, 99m, 100m, 84m, 85m),  // bearish, large body, closes below midpoint (90) of first
        ];

        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect(candles);

        result.Should().Contain(m => m.Kind == CandlestickPatternKind.EveningStar && m.Bias == PatternBias.Bearish && m.Timestamp == candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Detect_WithEmptyCandles_ReturnsEmpty()
    {
        IReadOnlyList<CandlestickPatternMatch> result = CandlestickPatternDetector.Detect([]);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullCandles_Throws()
    {
        Action act = () => CandlestickPatternDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_WithNonPositiveTrendLookback_Throws(int trendLookback)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => CandlestickPatternDetector.Detect(candles, trendLookback);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
