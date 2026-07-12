using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class OrderBookSnapshotTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OrderBookLevel bid = OrderBookLevel.Create(49999m, 1m);
        OrderBookLevel ask = OrderBookLevel.Create(50001m, 2m);

        OrderBookSnapshot snapshot = OrderBookSnapshot.Create(Symbol.Create("BTCUSDT"), 1000, [bid], [ask], Now());

        snapshot.LastUpdateId.Should().Be(1000);
        snapshot.Bids.Should().ContainSingle().Which.Should().Be(bid);
        snapshot.Asks.Should().ContainSingle().Which.Should().Be(ask);
    }

    [Fact]
    public void Create_WithNegativeLastUpdateId_Throws()
    {
        Action act = () => OrderBookSnapshot.Create(Symbol.Create("BTCUSDT"), -1, [], [], Now());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroLastUpdateId_IsAllowed()
    {
        OrderBookSnapshot snapshot = OrderBookSnapshot.Create(Symbol.Create("BTCUSDT"), 0, [], [], Now());

        snapshot.LastUpdateId.Should().Be(0);
    }
}
