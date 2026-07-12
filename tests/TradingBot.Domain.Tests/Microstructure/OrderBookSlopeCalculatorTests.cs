using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class OrderBookSlopeCalculatorTests
{
    [Fact]
    public void Calculate_ConstantQuantityPerLevel_ComputesExpectedSlope()
    {
        // Every level has quantity 2, so cumulative volume vs. distance from best is exactly
        // linear (y = 2x + 2) - a hand-verifiable least-squares fit.
        List<OrderBookLevel> bids =
        [
            OrderBookLevel.Create(100m, 2m),
            OrderBookLevel.Create(99m, 2m),
            OrderBookLevel.Create(98m, 2m),
            OrderBookLevel.Create(97m, 2m),
        ];
        List<OrderBookLevel> asks =
        [
            OrderBookLevel.Create(101m, 2m),
            OrderBookLevel.Create(102m, 2m),
            OrderBookLevel.Create(103m, 2m),
            OrderBookLevel.Create(104m, 2m),
        ];

        OrderBookSlope? result = OrderBookSlopeCalculator.Calculate(bids, asks);

        result.Should().NotBeNull();
        result!.BidSlope.Should().Be(2m);
        result.AskSlope.Should().Be(2m);
    }

    [Fact]
    public void Calculate_FewerThanTwoBidLevels_ReturnsNull()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 1m)];
        List<OrderBookLevel> asks = [OrderBookLevel.Create(101m, 1m), OrderBookLevel.Create(102m, 1m)];

        OrderBookSlope? result = OrderBookSlopeCalculator.Calculate(bids, asks);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_FewerThanTwoAskLevels_ReturnsNull()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 1m), OrderBookLevel.Create(99m, 1m)];
        List<OrderBookLevel> asks = [OrderBookLevel.Create(101m, 1m)];

        OrderBookSlope? result = OrderBookSlopeCalculator.Calculate(bids, asks);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithNullBids_Throws()
    {
        Action act = () => OrderBookSlopeCalculator.Calculate(null!, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Calculate_WithNullAsks_Throws()
    {
        Action act = () => OrderBookSlopeCalculator.Calculate([], null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
