using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class SpreadCalculatorTests
{
    [Fact]
    public void Calculate_KnownBidAsk_ComputesExpectedSpread()
    {
        OrderBookLevel bid = OrderBookLevel.Create(99m, 1m);
        OrderBookLevel ask = OrderBookLevel.Create(101m, 1m);

        BidAskSpread? result = SpreadCalculator.Calculate(bid, ask);

        result.Should().NotBeNull();
        result!.AbsoluteSpread.Should().Be(2m);
        result.SpreadBasisPoints.Should().Be(200m);
    }

    [Fact]
    public void Calculate_MissingBid_ReturnsNull()
    {
        OrderBookLevel ask = OrderBookLevel.Create(101m, 1m);

        BidAskSpread? result = SpreadCalculator.Calculate(null, ask);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_MissingAsk_ReturnsNull()
    {
        OrderBookLevel bid = OrderBookLevel.Create(99m, 1m);

        BidAskSpread? result = SpreadCalculator.Calculate(bid, null);

        result.Should().BeNull();
    }

    [Fact]
    public void Calculate_BothMissing_ReturnsNull()
    {
        BidAskSpread? result = SpreadCalculator.Calculate(null, null);

        result.Should().BeNull();
    }
}
