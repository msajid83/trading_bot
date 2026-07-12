using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

public static class AggressorRatioCalculator
{
    public static AggressorRatio? Calculate(IReadOnlyList<NormalizedTrade> trades)
    {
        Guard.AgainstNull(trades, nameof(trades));

        if (trades.Count == 0)
        {
            return null;
        }

        int buyerInitiated = trades.Count(t => !t.IsBuyerMarketMaker);
        int sellerInitiated = trades.Count - buyerInitiated;

        return new AggressorRatio(buyerInitiated, sellerInitiated, (decimal)buyerInitiated / trades.Count);
    }
}
