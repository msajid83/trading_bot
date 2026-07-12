using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class StreamSubscriptionTests
{
    [Theory]
    [InlineData(MarketDataStreamKind.Trade)]
    [InlineData(MarketDataStreamKind.AggregateTrade)]
    [InlineData(MarketDataStreamKind.Ticker)]
    [InlineData(MarketDataStreamKind.BookTicker)]
    [InlineData(MarketDataStreamKind.Depth)]
    public void Create_WithNonKlineKind_HasNoKlineInterval(MarketDataStreamKind kind)
    {
        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), kind);

        subscription.Kind.Should().Be(kind);
        subscription.KlineInterval.Should().BeNull();
    }

    [Fact]
    public void Create_WithKlineKindViaTheNonIntervalOverload_Throws()
    {
        Action act = () => StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.Kline);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithKlineInterval_SetsKindToKlineAndCarriesTheInterval()
    {
        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), KlineInterval.OneMinute);

        subscription.Kind.Should().Be(MarketDataStreamKind.Kline);
        subscription.KlineInterval.Should().Be(KlineInterval.OneMinute);
    }
}
