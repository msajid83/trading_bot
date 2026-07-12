using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// How lopsided the order book is between bids and asks, over whatever levels the caller passes
/// in (the top N levels, a price-banded subset, or the whole book — the caller decides the
/// window). <see cref="DepthImbalance.ImbalanceRatio"/> ranges from -1 (all volume on the ask
/// side) to +1 (all volume on the bid side). Returns <see langword="null"/> if both sides are
/// completely empty of volume — an imbalance is undefined with nothing to compare.
/// </summary>
public static class DepthImbalanceCalculator
{
    public static DepthImbalance? Calculate(IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));

        decimal bidVolume = bids.Sum(l => l.Quantity);
        decimal askVolume = asks.Sum(l => l.Quantity);
        decimal total = bidVolume + askVolume;

        if (total == 0m)
        {
            return null;
        }

        return new DepthImbalance(bidVolume, askVolume, (bidVolume - askVolume) / total);
    }
}
