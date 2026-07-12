using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.MarketData;

public sealed class TradeNormalizerTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Normalize_TradeEvent_MapsAllFields()
    {
        TradeEvent trade = TradeEvent.Create(BtcUsdt, Now, tradeId: 7, price: 100m, quantity: 2m, tradeTimeUtc: Now, isBuyerMarketMaker: true);

        NormalizedTrade? result = TradeNormalizer.Normalize(trade);

        result.Should().NotBeNull();
        result!.Symbol.Should().Be(BtcUsdt);
        result.SourceTradeId.Should().Be(7);
        result.Price.Should().Be(100m);
        result.Quantity.Should().Be(2m);
        result.TradeTimeUtc.Should().Be(Now);
        result.IsBuyerMarketMaker.Should().BeTrue();
    }

    [Fact]
    public void Normalize_AggregateTradeEvent_MapsAllFields()
    {
        AggregateTradeEvent aggTrade = AggregateTradeEvent.Create(
            BtcUsdt, Now, aggregateTradeId: 9, price: 101m, quantity: 3m, firstTradeId: 1, lastTradeId: 3, tradeTimeUtc: Now, isBuyerMarketMaker: false);

        NormalizedTrade? result = TradeNormalizer.Normalize(aggTrade);

        result.Should().NotBeNull();
        result!.SourceTradeId.Should().Be(9);
        result.Price.Should().Be(101m);
        result.Quantity.Should().Be(3m);
        result.IsBuyerMarketMaker.Should().BeFalse();
    }

    [Fact]
    public void Normalize_NonTradeEvent_ReturnsNull()
    {
        BookTickerEvent bookTicker = BookTickerEvent.Create(BtcUsdt, Now, updateId: 1, bestBidPrice: 99m, bestBidQuantity: 1m, bestAskPrice: 101m, bestAskQuantity: 1m);

        NormalizedTrade? result = TradeNormalizer.Normalize(bookTicker);

        result.Should().BeNull();
    }
}
