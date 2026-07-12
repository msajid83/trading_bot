using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class MicrostructureDataQualityAssessorTests
{
    private static Instant At(int minute) => CandleFixture.At(minute);

    private static List<OrderBookLevel> Levels(int count, decimal startPrice, bool descending) =>
        [.. Enumerable.Range(0, count).Select(i => OrderBookLevel.Create(descending ? startPrice - i : startPrice + i, 1m))];

    [Fact]
    public void Assess_HealthyBook_ReturnsHigh()
    {
        List<OrderBookLevel> bids = Levels(5, 99m, descending: true);
        List<OrderBookLevel> asks = Levels(5, 101m, descending: false);

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            bids, asks, lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5), minimumLevels: 5);

        result.Level.Should().Be(DataQualityLevel.High);
        result.Issues.Should().BeEmpty();
    }

    [Fact]
    public void Assess_EmptyBidSide_ReturnsInvalid()
    {
        List<OrderBookLevel> asks = Levels(5, 101m, descending: false);

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            [], asks, lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5));

        result.Level.Should().Be(DataQualityLevel.Invalid);
    }

    [Fact]
    public void Assess_CrossedBook_ReturnsInvalid()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(102m, 1m)];
        List<OrderBookLevel> asks = [OrderBookLevel.Create(101m, 1m)];

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            bids, asks, lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5));

        result.Level.Should().Be(DataQualityLevel.Invalid);
    }

    [Fact]
    public void Assess_StaleOnly_ReturnsMedium()
    {
        List<OrderBookLevel> bids = Levels(5, 99m, descending: true);
        List<OrderBookLevel> asks = Levels(5, 101m, descending: false);

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            bids, asks, lastUpdateUtc: At(0), nowUtc: At(1), staleThreshold: TimeSpan.FromSeconds(5), minimumLevels: 5);

        result.Level.Should().Be(DataQualityLevel.Medium);
        result.Issues.Should().ContainSingle();
    }

    [Fact]
    public void Assess_ThinOnly_ReturnsMedium()
    {
        List<OrderBookLevel> bids = Levels(2, 99m, descending: true);
        List<OrderBookLevel> asks = Levels(5, 101m, descending: false);

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            bids, asks, lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5), minimumLevels: 5);

        result.Level.Should().Be(DataQualityLevel.Medium);
        result.Issues.Should().ContainSingle();
    }

    [Fact]
    public void Assess_StaleAndThin_ReturnsLow()
    {
        List<OrderBookLevel> bids = Levels(2, 99m, descending: true);
        List<OrderBookLevel> asks = Levels(2, 101m, descending: false);

        DataQualityAssessment result = MicrostructureDataQualityAssessor.Assess(
            bids, asks, lastUpdateUtc: At(0), nowUtc: At(1), staleThreshold: TimeSpan.FromSeconds(5), minimumLevels: 5);

        result.Level.Should().Be(DataQualityLevel.Low);
        result.Issues.Should().HaveCount(2);
    }

    [Fact]
    public void Assess_WithNullBids_Throws()
    {
        Action act = () => MicrostructureDataQualityAssessor.Assess(
            null!, [], lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5));

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Assess_WithNullAsks_Throws()
    {
        Action act = () => MicrostructureDataQualityAssessor.Assess(
            [], null!, lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5));

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Assess_WithNonPositiveMinimumLevels_Throws()
    {
        Action act = () => MicrostructureDataQualityAssessor.Assess(
            [], [], lastUpdateUtc: At(0), nowUtc: At(0), staleThreshold: TimeSpan.FromSeconds(5), minimumLevels: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
