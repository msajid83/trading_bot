using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesRiskParametersTests
{
    [Fact]
    public void Default_HasConservativeValues()
    {
        FuturesRiskParameters parameters = FuturesRiskParameters.Default;

        parameters.MaxLeverage.Should().Be(10);
        parameters.MinLiquidationDistancePercent.Value.Should().Be(0.15m);
        parameters.MaxMaintenanceMarginRatio.Value.Should().Be(0.5m);
        parameters.MinFundingAdjustedEdgeBasisPoints.Should().Be(0m);
    }

    [Fact]
    public void Create_ZeroMaxLeverage_Throws()
    {
        Action act = () => FuturesRiskParameters.Create(
            0, Percentage.FromPercent(15m), Percentage.FromPercent(50m), Percentage.FromPercent(0.5m), 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeMinFundingAdjustedEdge_Succeeds()
    {
        FuturesRiskParameters parameters = FuturesRiskParameters.Create(
            10, Percentage.FromPercent(15m), Percentage.FromPercent(50m), Percentage.FromPercent(0.5m), -5m);

        parameters.MinFundingAdjustedEdgeBasisPoints.Should().Be(-5m, "a negative floor tolerates a small funding-adjusted loss, a valid operator choice");
    }
}
