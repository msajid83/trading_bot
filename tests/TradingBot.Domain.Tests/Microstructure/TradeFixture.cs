using TradingBot.Domain.MarketData;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Microstructure;

internal static class TradeFixture
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    public static NormalizedTrade Trade(int minute, decimal price, decimal quantity, bool isBuyerMarketMaker) =>
        NormalizedTrade.Create(BtcUsdt, sourceTradeId: minute, price, quantity, CandleFixture.At(minute), isBuyerMarketMaker);
}
