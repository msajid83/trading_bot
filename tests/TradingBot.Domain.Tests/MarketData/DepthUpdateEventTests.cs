using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class DepthUpdateEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OrderBookLevel bid = OrderBookLevel.Create(49999m, 1m);
        OrderBookLevel ask = OrderBookLevel.Create(50001m, 2m);

        DepthUpdateEvent diff = DepthUpdateEvent.Create(Symbol.Create("BTCUSDT"), Now(), 100, 105, [bid], [ask]);

        diff.FirstUpdateId.Should().Be(100);
        diff.FinalUpdateId.Should().Be(105);
        diff.Bids.Should().ContainSingle().Which.Should().Be(bid);
        diff.Asks.Should().ContainSingle().Which.Should().Be(ask);
    }

    [Fact]
    public void Create_WithFinalUpdateIdBeforeFirstUpdateId_Throws()
    {
        Action act = () => DepthUpdateEvent.Create(Symbol.Create("BTCUSDT"), Now(), 105, 100, [], []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithFirstUpdateIdEqualToFinalUpdateId_Succeeds()
    {
        DepthUpdateEvent diff = DepthUpdateEvent.Create(Symbol.Create("BTCUSDT"), Now(), 100, 100, [], []);

        diff.FirstUpdateId.Should().Be(diff.FinalUpdateId);
    }

    [Fact]
    public void Create_WithNullBids_Throws()
    {
        Action act = () => DepthUpdateEvent.Create(Symbol.Create("BTCUSDT"), Now(), 100, 105, null!, []);

        act.Should().Throw<ArgumentNullException>();
    }
}
