using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class TickerEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static TickerEvent CreateSut(decimal lastPrice = 50000m, decimal baseVolume = 100m, decimal quoteVolume = 100m, long tradeCount = 10) =>
        TickerEvent.Create(
            Symbol.Create("BTCUSDT"), Now(), 100m, 0.2m, 49950m, lastPrice, 49800m, 51000m, 49500m,
            baseVolume, quoteVolume, Now(), Now(), tradeCount);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        TickerEvent ticker = CreateSut(lastPrice: 50000m, tradeCount: 42);

        ticker.LastPrice.Should().Be(50000m);
        ticker.TradeCount.Should().Be(42);
    }

    [Fact]
    public void Create_WithZeroLastPrice_Throws()
    {
        Action act = () => CreateSut(lastPrice: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeBaseVolume_Throws()
    {
        Action act = () => CreateSut(baseVolume: -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeTradeCount_Throws()
    {
        Action act = () => CreateSut(tradeCount: -1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
