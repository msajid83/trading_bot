using TradingBot.Domain.Futures;
using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesLiquidationCalculatorTests
{
    // ---- Normal ----

    [Fact]
    public void EstimateLiquidationPrice_Long_IsBelowEntryPrice()
    {
        decimal liquidationPrice = FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 10, TradeSide.Buy, 0.005m);

        liquidationPrice.Should().BeLessThan(50_000m);
        liquidationPrice.Should().Be(50_000m * (1m - 0.1m + 0.005m));
    }

    [Fact]
    public void EstimateLiquidationPrice_Short_IsAboveEntryPrice()
    {
        decimal liquidationPrice = FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 10, TradeSide.Sell, 0.005m);

        liquidationPrice.Should().BeGreaterThan(50_000m);
        liquidationPrice.Should().Be(50_000m * (1m + 0.1m - 0.005m));
    }

    [Fact]
    public void EstimateLiquidationPrice_HigherLeverage_MovesLiquidationPriceCloserToEntry()
    {
        decimal lowLeverage = FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 5, TradeSide.Buy, 0.005m);
        decimal highLeverage = FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 20, TradeSide.Buy, 0.005m);

        highLeverage.Should().BeGreaterThan(lowLeverage, "higher leverage means less price movement is tolerated before liquidation");
    }

    [Fact]
    public void EstimateLiquidationDistancePercent_ComputesAbsoluteFractionalDistance()
    {
        decimal distance = FuturesLiquidationCalculator.EstimateLiquidationDistancePercent(50_000m, 45_000m);

        distance.Should().Be(0.1m);
    }

    // ---- Boundary ----

    [Fact]
    public void EstimateLiquidationPrice_LeverageOne_YieldsMaximumDistance()
    {
        decimal liquidationPrice = FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 1, TradeSide.Buy, 0m);

        liquidationPrice.Should().Be(0m);
    }

    [Fact]
    public void EstimateLiquidationDistancePercent_LiquidationEqualsEntry_IsZero()
    {
        decimal distance = FuturesLiquidationCalculator.EstimateLiquidationDistancePercent(50_000m, 50_000m);

        distance.Should().Be(0m);
    }

    // ---- Failure ----

    [Fact]
    public void EstimateLiquidationPrice_ZeroEntryPrice_Throws()
    {
        Action act = () => FuturesLiquidationCalculator.EstimateLiquidationPrice(0m, 10, TradeSide.Buy, 0.005m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void EstimateLiquidationPrice_ZeroLeverage_Throws()
    {
        Action act = () => FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 0, TradeSide.Buy, 0.005m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void EstimateLiquidationPrice_NegativeMaintenanceMarginRate_Throws()
    {
        Action act = () => FuturesLiquidationCalculator.EstimateLiquidationPrice(50_000m, 10, TradeSide.Buy, -0.01m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void EstimateLiquidationDistancePercent_ZeroEntryPrice_Throws()
    {
        Action act = () => FuturesLiquidationCalculator.EstimateLiquidationDistancePercent(0m, 100m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
