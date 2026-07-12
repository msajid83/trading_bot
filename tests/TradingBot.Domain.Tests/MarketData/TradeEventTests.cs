using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class TradeEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        Instant now = Now();

        TradeEvent trade = TradeEvent.Create(Symbol.Create("BTCUSDT"), now, 12345, 50000m, 0.01m, now, isBuyerMarketMaker: true);

        trade.Symbol.Value.Should().Be("BTCUSDT");
        trade.TradeId.Should().Be(12345);
        trade.Price.Should().Be(50000m);
        trade.Quantity.Should().Be(0.01m);
        trade.IsBuyerMarketMaker.Should().BeTrue();
    }

    [Fact]
    public void Create_WithZeroPrice_Throws()
    {
        Action act = () => TradeEvent.Create(Symbol.Create("BTCUSDT"), Now(), 1, 0m, 0.01m, Now(), true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroQuantity_Throws()
    {
        Action act = () => TradeEvent.Create(Symbol.Create("BTCUSDT"), Now(), 1, 50000m, 0m, Now(), true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
