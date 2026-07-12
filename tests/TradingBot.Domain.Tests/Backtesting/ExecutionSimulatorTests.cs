using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Backtesting;

public sealed class ExecutionSimulatorTests
{
    private static SimulatedExecutionConfig Config(decimal spreadBps = 0m, decimal slippageBps = 0m, decimal feeBps = 0m) =>
        SimulatedExecutionConfig.Create(feeBps, spreadBps, slippageBps, latencyBars: 1, Percentage.FromPercent(100m));

    [Fact]
    public void SimulateFillPrice_Buy_AppliesHalfSpreadPlusSlippageUnfavorably()
    {
        decimal price = ExecutionSimulator.SimulateFillPrice(100m, TradeSide.Buy, Config(spreadBps: 20m, slippageBps: 10m));

        // adverse = spread/2 + slippage = 10 + 10 = 20bps of 100 = 0.2
        price.Should().Be(100.2m);
    }

    [Fact]
    public void SimulateFillPrice_Sell_AppliesHalfSpreadPlusSlippageUnfavorably()
    {
        decimal price = ExecutionSimulator.SimulateFillPrice(100m, TradeSide.Sell, Config(spreadBps: 20m, slippageBps: 10m));

        price.Should().Be(99.8m);
    }

    [Fact]
    public void SimulateFillPrice_NoSpreadOrSlippage_ReturnsReferencePriceUnchanged()
    {
        decimal buyPrice = ExecutionSimulator.SimulateFillPrice(100m, TradeSide.Buy, Config());
        decimal sellPrice = ExecutionSimulator.SimulateFillPrice(100m, TradeSide.Sell, Config());

        buyPrice.Should().Be(100m);
        sellPrice.Should().Be(100m);
    }

    [Fact]
    public void ComputeFillableQuantity_RequestedFitsWithinCapacity_ReturnsRequested()
    {
        decimal fillable = ExecutionSimulator.ComputeFillableQuantity(10m, barVolume: 20m, Percentage.FromPercent(50m));

        fillable.Should().Be(10m);
    }

    [Fact]
    public void ComputeFillableQuantity_RequestedExceedsCapacity_CapsToCapacity()
    {
        decimal fillable = ExecutionSimulator.ComputeFillableQuantity(10m, barVolume: 10m, Percentage.FromPercent(30m));

        fillable.Should().Be(3m);
    }

    [Fact]
    public void ComputeFillableQuantity_ZeroVolume_ReturnsZero()
    {
        decimal fillable = ExecutionSimulator.ComputeFillableQuantity(10m, barVolume: 0m, Percentage.FromPercent(100m));

        fillable.Should().Be(0m);
    }

    [Fact]
    public void ComputeFee_AppliesBasisPointsToNotional()
    {
        decimal fee = ExecutionSimulator.ComputeFee(1000m, feeRateBasisPoints: 10m);

        fee.Should().Be(1m);
    }
}
