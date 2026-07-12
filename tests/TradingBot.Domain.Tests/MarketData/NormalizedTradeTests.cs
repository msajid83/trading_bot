using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class NormalizedTradeTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidValues_PopulatesAllFields()
    {
        NormalizedTrade trade = NormalizedTrade.Create(BtcUsdt, 42, 100m, 1.5m, Now, isBuyerMarketMaker: true);

        trade.Symbol.Should().Be(BtcUsdt);
        trade.SourceTradeId.Should().Be(42);
        trade.Price.Should().Be(100m);
        trade.Quantity.Should().Be(1.5m);
        trade.TradeTimeUtc.Should().Be(Now);
        trade.IsBuyerMarketMaker.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositivePrice_Throws(decimal price)
    {
        Action act = () => NormalizedTrade.Create(BtcUsdt, 1, price, 1m, Now, isBuyerMarketMaker: false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveQuantity_Throws(decimal quantity)
    {
        Action act = () => NormalizedTrade.Create(BtcUsdt, 1, 100m, quantity, Now, isBuyerMarketMaker: false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
