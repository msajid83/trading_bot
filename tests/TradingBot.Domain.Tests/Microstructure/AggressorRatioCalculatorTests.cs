using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class AggressorRatioCalculatorTests
{
    [Fact]
    public void Calculate_KnownTrades_ComputesExpectedFraction()
    {
        List<NormalizedTrade> trades =
        [
            TradeFixture.Trade(0, 100m, 1m, isBuyerMarketMaker: false),
            TradeFixture.Trade(1, 100m, 1m, isBuyerMarketMaker: false),
            TradeFixture.Trade(2, 100m, 1m, isBuyerMarketMaker: false),
            TradeFixture.Trade(3, 100m, 1m, isBuyerMarketMaker: true),
        ];

        AggressorRatio? result = AggressorRatioCalculator.Calculate(trades);

        result.Should().NotBeNull();
        result!.BuyerInitiatedCount.Should().Be(3);
        result.SellerInitiatedCount.Should().Be(1);
        result.BuyerInitiatedFraction.Should().Be(0.75m);
    }

    [Fact]
    public void Calculate_EmptyTrades_ReturnsNull()
    {
        AggressorRatio? result = AggressorRatioCalculator.Calculate([]);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithNullTrades_Throws()
    {
        Action act = () => AggressorRatioCalculator.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
