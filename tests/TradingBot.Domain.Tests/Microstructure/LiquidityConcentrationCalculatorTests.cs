using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class LiquidityConcentrationCalculatorTests
{
    [Fact]
    public void Calculate_SingleLevel_HhiIsOne()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 50m)];

        LiquidityConcentration result = LiquidityConcentrationCalculator.Calculate(bids, []);

        result.BidHhi.Should().Be(1m);
    }

    [Fact]
    public void Calculate_FourEvenLevels_ComputesExpectedHhi()
    {
        List<OrderBookLevel> asks =
        [
            OrderBookLevel.Create(101m, 25m),
            OrderBookLevel.Create(102m, 25m),
            OrderBookLevel.Create(103m, 25m),
            OrderBookLevel.Create(104m, 25m),
        ];

        LiquidityConcentration result = LiquidityConcentrationCalculator.Calculate([], asks);

        result.AskHhi.Should().Be(0.25m);
    }

    [Fact]
    public void Calculate_ZeroVolumeSide_ReturnsNullForThatSide()
    {
        LiquidityConcentration result = LiquidityConcentrationCalculator.Calculate([], []);

        result.BidHhi.Should().BeNull();
        result.AskHhi.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithNullBids_Throws()
    {
        Action act = () => LiquidityConcentrationCalculator.Calculate(null!, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Calculate_WithNullAsks_Throws()
    {
        Action act = () => LiquidityConcentrationCalculator.Calculate([], null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
