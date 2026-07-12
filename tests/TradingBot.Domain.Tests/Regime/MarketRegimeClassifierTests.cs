using TradingBot.Domain.Microstructure;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using static TradingBot.Domain.Tests.Regime.RegimeEvidenceFixture;

namespace TradingBot.Domain.Tests.Regime;

public sealed class MarketRegimeClassifierTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Classify_InvalidDataQuality_ReturnsAbnormalEvenWithStrongTrendEvidence()
    {
        // High ADX would otherwise mean Trending - Abnormal must win regardless.
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(
            Evidence(adxValue: 40m, plusDi: 30m, minusDi: 5m, dataQuality: DataQualityLevel.Invalid), Now);

        result.Regime.Should().Be(MarketRegime.Abnormal);
    }

    [Fact]
    public void Classify_AbnormalBarRange_ReturnsAbnormal()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(hasAbnormalBarRange: true), Now);

        result.Regime.Should().Be(MarketRegime.Abnormal);
    }

    [Fact]
    public void Classify_ConfirmedUpwardBreakout_ReturnsBreakoutBullish()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(
            Evidence(hasRecentConfirmedBreakout: true, confirmedBreakoutDirection: BreakoutDirection.Upward), Now);

        result.Regime.Should().Be(MarketRegime.Breakout);
        result.TrendDirection.Should().Be(SignalDirection.Bullish);
    }

    [Fact]
    public void Classify_ConfirmedDownwardBreakout_ReturnsBreakoutBearish()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(
            Evidence(hasRecentConfirmedBreakout: true, confirmedBreakoutDirection: BreakoutDirection.Downward), Now);

        result.Regime.Should().Be(MarketRegime.Breakout);
        result.TrendDirection.Should().Be(SignalDirection.Bearish);
    }

    [Fact]
    public void Classify_BreakoutTakesPriorityOverTrending()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(
            Evidence(adxValue: 40m, plusDi: 30m, minusDi: 5m, hasRecentConfirmedBreakout: true, confirmedBreakoutDirection: BreakoutDirection.Upward),
            Now);

        result.Regime.Should().Be(MarketRegime.Breakout);
    }

    [Fact]
    public void Classify_HighAdxWithPlusDiDominant_ReturnsTrendingBullish()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 30m, plusDi: 25m, minusDi: 10m), Now);

        result.Regime.Should().Be(MarketRegime.Trending);
        result.TrendDirection.Should().Be(SignalDirection.Bullish);
    }

    [Fact]
    public void Classify_HighAdxWithMinusDiDominant_ReturnsTrendingBearish()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 30m, plusDi: 10m, minusDi: 25m), Now);

        result.Regime.Should().Be(MarketRegime.Trending);
        result.TrendDirection.Should().Be(SignalDirection.Bearish);
    }

    [Fact]
    public void Classify_HighAdxWithEqualDi_ReturnsTrendingNeutral()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 30m, plusDi: 15m, minusDi: 15m), Now);

        result.Regime.Should().Be(MarketRegime.Trending);
        result.TrendDirection.Should().Be(SignalDirection.Neutral);
    }

    [Fact]
    public void Classify_AdxAtThreshold_HasZeroConfidence()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 25m, plusDi: 20m, minusDi: 5m), Now, trendAdxThreshold: 25m);

        result.Confidence.Value.Should().Be(0m);
    }

    [Fact]
    public void Classify_AdxAtConfidenceCeiling_HasFullConfidence()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 50m, plusDi: 40m, minusDi: 5m), Now, trendAdxThreshold: 25m);

        result.Confidence.Value.Should().Be(1m);
    }

    [Fact]
    public void Classify_AdxBeyondConfidenceCeiling_ClampsToFullConfidence()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 90m, plusDi: 40m, minusDi: 5m), Now, trendAdxThreshold: 25m);

        result.Confidence.Value.Should().Be(1m);
    }

    [Fact]
    public void Classify_TrendingTakesPriorityOverVolatile()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(
            Evidence(adxValue: 30m, plusDi: 25m, minusDi: 5m, atrRatio: 3m), Now);

        result.Regime.Should().Be(MarketRegime.Trending);
    }

    [Fact]
    public void Classify_HighAtrRatio_ReturnsVolatile()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(atrRatio: 2m), Now);

        result.Regime.Should().Be(MarketRegime.Volatile);
        result.TrendDirection.Should().BeNull();
    }

    [Fact]
    public void Classify_AtrRatioAtThreshold_HasZeroConfidence()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(atrRatio: 1.5m), Now, volatilityAtrRatioThreshold: 1.5m);

        result.Confidence.Value.Should().Be(0m);
    }

    [Fact]
    public void Classify_VolatileTakesPriorityOverRanging()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(atrRatio: 2m, isPriceWithinRange: true), Now);

        result.Regime.Should().Be(MarketRegime.Volatile);
    }

    [Fact]
    public void Classify_PriceWithinRangeAndLowAdx_ReturnsRanging()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(adxValue: 5m, isPriceWithinRange: true), Now);

        result.Regime.Should().Be(MarketRegime.Ranging);
    }

    [Fact]
    public void Classify_RangingConfidence_ScalesInverselyWithAdx()
    {
        // trendAdxThreshold=25: ADX=0 -> confidence 1; ADX=12.5 (half threshold) -> confidence 0.5.
        MarketRegimeClassification zeroAdx = MarketRegimeClassifier.Classify(Evidence(adxValue: 0m, isPriceWithinRange: true), Now);
        MarketRegimeClassification halfAdx = MarketRegimeClassifier.Classify(Evidence(adxValue: 12.5m, isPriceWithinRange: true), Now);

        zeroAdx.Confidence.Value.Should().Be(1m);
        halfAdx.Confidence.Value.Should().Be(0.5m);
    }

    [Fact]
    public void Classify_NoRuleMatches_ReturnsUncertain()
    {
        MarketRegimeClassification result = MarketRegimeClassifier.Classify(Evidence(), Now);

        result.Regime.Should().Be(MarketRegime.Uncertain);
    }

    [Fact]
    public void Classify_WithNullEvidence_Throws()
    {
        Action act = () => MarketRegimeClassifier.Classify(null!, Now);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Classify_WithNonPositiveTrendThreshold_Throws(decimal threshold)
    {
        Action act = () => MarketRegimeClassifier.Classify(Evidence(), Now, trendAdxThreshold: threshold);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Classify_WithNonPositiveVolatilityThreshold_Throws(decimal threshold)
    {
        Action act = () => MarketRegimeClassifier.Classify(Evidence(), Now, volatilityAtrRatioThreshold: threshold);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Classify_WithOutOfRangeBreakoutConfidence_Throws(double confidence)
    {
        Action act = () => MarketRegimeClassifier.Classify(Evidence(), Now, breakoutConfidence: (decimal)confidence);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
