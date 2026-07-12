using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class DepthImbalanceCalculatorTests
{
    [Fact]
    public void Calculate_KnownVolumes_ComputesExpectedRatio()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(99m, 20m), OrderBookLevel.Create(98m, 10m)];
        List<OrderBookLevel> asks = [OrderBookLevel.Create(101m, 5m), OrderBookLevel.Create(102m, 5m)];

        DepthImbalance? result = DepthImbalanceCalculator.Calculate(bids, asks);

        result.Should().NotBeNull();
        result!.BidVolume.Should().Be(30m);
        result.AskVolume.Should().Be(10m);
        result.ImbalanceRatio.Should().Be(0.5m);
    }

    [Fact]
    public void Calculate_OnlyBidSideHasVolume_IsFullyPositive()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(99m, 10m)];

        DepthImbalance? result = DepthImbalanceCalculator.Calculate(bids, []);

        result.Should().NotBeNull();
        result!.ImbalanceRatio.Should().Be(1m);
    }

    [Fact]
    public void Calculate_BothSidesEmpty_ReturnsNull()
    {
        DepthImbalance? result = DepthImbalanceCalculator.Calculate([], []);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithNullBids_Throws()
    {
        Action act = () => DepthImbalanceCalculator.Calculate(null!, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Calculate_WithNullAsks_Throws()
    {
        Action act = () => DepthImbalanceCalculator.Calculate([], null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
