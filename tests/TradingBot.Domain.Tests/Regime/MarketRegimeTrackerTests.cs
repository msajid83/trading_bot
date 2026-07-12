using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using static TradingBot.Domain.Tests.Regime.RegimeEvidenceFixture;

namespace TradingBot.Domain.Tests.Regime;

public sealed class MarketRegimeTrackerTests
{
    private static Instant At(int seconds) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds));

    private static readonly MarketRegimeEvidence RangingEvidence = Evidence(adxValue: 5m, isPriceWithinRange: true);
    private static readonly MarketRegimeEvidence TrendingEvidence = Evidence(adxValue: 30m, plusDi: 25m, minusDi: 5m);
    private static readonly MarketRegimeEvidence VolatileEvidence = Evidence(atrRatio: 2m);

    [Fact]
    public void Evaluate_FirstCall_AdoptsImmediately()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);

        MarketRegimeClassification result = tracker.Evaluate(RangingEvidence, At(0));

        result.Regime.Should().Be(MarketRegime.Ranging);
        tracker.Current!.Regime.Should().Be(MarketRegime.Ranging);
    }

    [Fact]
    public void Evaluate_AgreeingCandidate_StaysOnCurrentRegime()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));

        MarketRegimeClassification result = tracker.Evaluate(RangingEvidence, At(1));

        result.Regime.Should().Be(MarketRegime.Ranging);
    }

    [Fact]
    public void Evaluate_DisagreeingCandidateBelowConfirmationCount_DoesNotSwitch()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));

        tracker.Evaluate(TrendingEvidence, At(1));
        MarketRegimeClassification result = tracker.Evaluate(TrendingEvidence, At(2));

        result.Regime.Should().Be(MarketRegime.Ranging);
    }

    [Fact]
    public void Evaluate_DisagreeingCandidateReachingConfirmationCount_Switches()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));
        tracker.Evaluate(TrendingEvidence, At(1));
        tracker.Evaluate(TrendingEvidence, At(2));

        MarketRegimeClassification result = tracker.Evaluate(TrendingEvidence, At(3));

        result.Regime.Should().Be(MarketRegime.Trending);
    }

    [Fact]
    public void Evaluate_CandidateRevertingToCurrentRegime_ResetsThePendingCount()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));
        tracker.Evaluate(TrendingEvidence, At(1)); // pending Trending, count 1
        tracker.Evaluate(RangingEvidence, At(2));  // reverts to current - pending reset

        // Only two more Trending evaluations follow the reset - not enough to reach 3.
        tracker.Evaluate(TrendingEvidence, At(3));
        MarketRegimeClassification result = tracker.Evaluate(TrendingEvidence, At(4));

        result.Regime.Should().Be(MarketRegime.Ranging);
    }

    [Fact]
    public void Evaluate_PendingRegimeChangingMidway_RestartsTheCounterForTheNewCandidate()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));
        tracker.Evaluate(TrendingEvidence, At(1)); // pending Trending, count 1
        tracker.Evaluate(VolatileEvidence, At(2)); // pending switches to Volatile, count resets to 1

        MarketRegimeClassification stillRanging = tracker.Evaluate(VolatileEvidence, At(3)); // count 2
        stillRanging.Regime.Should().Be(MarketRegime.Ranging);

        MarketRegimeClassification result = tracker.Evaluate(VolatileEvidence, At(4)); // count 3 - switches
        result.Regime.Should().Be(MarketRegime.Volatile);
    }

    [Fact]
    public void Current_BeforeAnyEvaluation_IsNull()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create();

        tracker.Current.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveConfirmationCount_Throws(int confirmationCount)
    {
        Action act = () => MarketRegimeTracker.Create(confirmationCount);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Evaluate_ConcurrentAgreeingCalls_NeverThrowsOrCorruptsState()
    {
        MarketRegimeTracker tracker = MarketRegimeTracker.Create(confirmationCount: 3);
        tracker.Evaluate(RangingEvidence, At(0));

        var tasks = Enumerable.Range(0, 100).Select(i => Task.Run(() => tracker.Evaluate(RangingEvidence, At(1))));
        await Task.WhenAll(tasks);

        tracker.Current!.Regime.Should().Be(MarketRegime.Ranging);
    }
}
