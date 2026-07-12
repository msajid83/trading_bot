using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// Volume-weighted buy/sell pressure over a window of recent trades. A trade's buyer is the
/// aggressor exactly when <see cref="NormalizedTrade.IsBuyerMarketMaker"/> is <see langword="false"/>
/// (the flag names the maker side, so the taker/aggressor is the other one).
/// <see cref="TradeFlowImbalance.ImbalanceRatio"/> ranges from -1 (all volume sell-initiated) to
/// +1 (all volume buy-initiated). Returns <see langword="null"/> for an empty window.
/// </summary>
public static class TradeFlowImbalanceCalculator
{
    public static TradeFlowImbalance? Calculate(IReadOnlyList<NormalizedTrade> trades)
    {
        Guard.AgainstNull(trades, nameof(trades));

        decimal buyVolume = trades.Where(t => !t.IsBuyerMarketMaker).Sum(t => t.Quantity);
        decimal sellVolume = trades.Where(t => t.IsBuyerMarketMaker).Sum(t => t.Quantity);
        decimal total = buyVolume + sellVolume;

        if (total == 0m)
        {
            return null;
        }

        return new TradeFlowImbalance(buyVolume, sellVolume, (buyVolume - sellVolume) / total);
    }
}
