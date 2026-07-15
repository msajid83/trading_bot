using TradingBot.Domain.Futures;
using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FundingAwareEdgeCalculatorTests
{
    // ---- Normal ----

    [Fact]
    public void EstimateFundingCostBasisPoints_LongPositivePositiveRate_IsAPositiveCost()
    {
        decimal cost = FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(0.0001m, 3, TradeSide.Buy);

        cost.Should().Be(3m, "longs pay when the funding rate is positive: 0.0001 * 3 * 10000 = 3bps");
    }

    [Fact]
    public void EstimateFundingCostBasisPoints_ShortPositiveRate_IsANegativeCost()
    {
        decimal cost = FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(0.0001m, 3, TradeSide.Sell);

        cost.Should().Be(-3m, "shorts receive (a rebate) when the funding rate is positive");
    }

    [Fact]
    public void EstimateFundingCostBasisPoints_LongNegativeRate_IsANegativeCost()
    {
        decimal cost = FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(-0.0002m, 2, TradeSide.Buy);

        cost.Should().Be(-4m, "longs receive when the funding rate is negative");
    }

    [Fact]
    public void CalculateNetEdgeBasisPoints_SubtractsFundingCostFromGrossEdge()
    {
        decimal netEdge = FundingAwareEdgeCalculator.CalculateNetEdgeBasisPoints(10m, 0.0001m, 3, TradeSide.Buy);

        netEdge.Should().Be(7m);
    }

    [Fact]
    public void CalculateNetEdgeBasisPoints_FundingRebateIncreasesNetEdge()
    {
        decimal netEdge = FundingAwareEdgeCalculator.CalculateNetEdgeBasisPoints(10m, 0.0001m, 3, TradeSide.Sell);

        netEdge.Should().Be(13m);
    }

    // ---- Boundary ----

    [Fact]
    public void EstimateFundingCostBasisPoints_ZeroFundingRate_IsZero()
    {
        decimal cost = FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(0m, 5, TradeSide.Buy);

        cost.Should().Be(0m);
    }

    [Fact]
    public void CalculateNetEdgeBasisPoints_CanGoNegative()
    {
        decimal netEdge = FundingAwareEdgeCalculator.CalculateNetEdgeBasisPoints(2m, 0.001m, 10, TradeSide.Buy);

        netEdge.Should().BeLessThan(0m);
    }

    // ---- Failure ----

    [Fact]
    public void EstimateFundingCostBasisPoints_ZeroHoldingPeriods_Throws()
    {
        Action act = () => FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(0.0001m, 0, TradeSide.Buy);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void EstimateFundingCostBasisPoints_NegativeHoldingPeriods_Throws()
    {
        Action act = () => FundingAwareEdgeCalculator.EstimateFundingCostBasisPoints(0.0001m, -1, TradeSide.Buy);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
