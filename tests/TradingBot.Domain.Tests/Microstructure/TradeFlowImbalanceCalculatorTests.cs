using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class TradeFlowImbalanceCalculatorTests
{
    [Fact]
    public void Calculate_KnownTrades_ComputesExpectedRatio()
    {
        List<NormalizedTrade> trades =
        [
            TradeFixture.Trade(0, 100m, 20m, isBuyerMarketMaker: false), // buy-initiated
            TradeFixture.Trade(1, 100m, 10m, isBuyerMarketMaker: false), // buy-initiated
            TradeFixture.Trade(2, 100m, 10m, isBuyerMarketMaker: true),  // sell-initiated
        ];

        TradeFlowImbalance? result = TradeFlowImbalanceCalculator.Calculate(trades);

        result.Should().NotBeNull();
        result!.BuyVolume.Should().Be(30m);
        result.SellVolume.Should().Be(10m);
        result.ImbalanceRatio.Should().Be(0.5m);
    }

    [Fact]
    public void Calculate_EmptyTrades_ReturnsNull()
    {
        TradeFlowImbalance? result = TradeFlowImbalanceCalculator.Calculate([]);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithNullTrades_Throws()
    {
        Action act = () => TradeFlowImbalanceCalculator.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
