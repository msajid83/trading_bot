using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class BookTickerEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        BookTickerEvent bookTicker = BookTickerEvent.Create(Symbol.Create("BTCUSDT"), Now(), 42, 49999m, 1.5m, 50001m, 2.5m);

        bookTicker.UpdateId.Should().Be(42);
        bookTicker.BestBidPrice.Should().Be(49999m);
        bookTicker.BestAskPrice.Should().Be(50001m);
    }

    [Fact]
    public void Create_WithZeroBestBidPrice_Throws()
    {
        Action act = () => BookTickerEvent.Create(Symbol.Create("BTCUSDT"), Now(), 1, 0m, 1m, 50001m, 1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeBestAskQuantity_Throws()
    {
        Action act = () => BookTickerEvent.Create(Symbol.Create("BTCUSDT"), Now(), 1, 49999m, 1m, 50001m, -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroBestBidQuantity_IsAllowed()
    {
        // A momentarily empty best level is a real, valid observation, not an error.
        BookTickerEvent bookTicker = BookTickerEvent.Create(Symbol.Create("BTCUSDT"), Now(), 1, 49999m, 0m, 50001m, 1m);

        bookTicker.BestBidQuantity.Should().Be(0m);
    }
}
