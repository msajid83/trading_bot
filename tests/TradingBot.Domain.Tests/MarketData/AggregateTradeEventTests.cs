using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class AggregateTradeEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        AggregateTradeEvent trade = AggregateTradeEvent.Create(
            Symbol.Create("BTCUSDT"), Now(), 999, 50000m, 0.5m, 100, 105, Now(), false);

        trade.AggregateTradeId.Should().Be(999);
        trade.FirstTradeId.Should().Be(100);
        trade.LastTradeId.Should().Be(105);
        trade.IsBuyerMarketMaker.Should().BeFalse();
    }

    [Fact]
    public void Create_WithLastTradeIdBeforeFirstTradeId_Throws()
    {
        Action act = () => AggregateTradeEvent.Create(
            Symbol.Create("BTCUSDT"), Now(), 999, 50000m, 0.5m, 105, 100, Now(), false);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithFirstTradeIdEqualToLastTradeId_Succeeds()
    {
        AggregateTradeEvent trade = AggregateTradeEvent.Create(
            Symbol.Create("BTCUSDT"), Now(), 999, 50000m, 0.5m, 100, 100, Now(), false);

        trade.FirstTradeId.Should().Be(trade.LastTradeId);
    }
}
