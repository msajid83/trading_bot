using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// Fits a least-squares line of cumulative volume against price distance from the best price, one
/// line per side. Needs at least two levels per side to fit a line; returns
/// <see langword="null"/> otherwise.
/// </summary>
public static class OrderBookSlopeCalculator
{
    public static OrderBookSlope? Calculate(IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));

        if (bids.Count < 2 || asks.Count < 2)
        {
            return null;
        }

        decimal bidSlope = FitSlope(bids, bids[0].Price, isBid: true);
        decimal askSlope = FitSlope(asks, asks[0].Price, isBid: false);

        return new OrderBookSlope(bidSlope, askSlope);
    }

    /// <summary>Ordinary least squares for cumulativeVolume = slope*distance + intercept (the
    /// intercept itself isn't reported - only the slope, the "how fast does depth build up"
    /// signal this type exists for). The denominator is provably nonzero: at least two levels at
    /// distinct prices guarantees at least two distinct distance values, so distance has nonzero
    /// variance.</summary>
    private static decimal FitSlope(IReadOnlyList<OrderBookLevel> levels, decimal bestPrice, bool isBid)
    {
        int n = levels.Count;
        decimal cumulative = 0m;
        decimal sumX = 0m, sumY = 0m, sumXY = 0m, sumXX = 0m;

        foreach (OrderBookLevel level in levels)
        {
            cumulative += level.Quantity;
            decimal distance = isBid ? bestPrice - level.Price : level.Price - bestPrice;

            sumX += distance;
            sumY += cumulative;
            sumXY += distance * cumulative;
            sumXX += distance * distance;
        }

        decimal denominator = (n * sumXX) - (sumX * sumX);
        return ((n * sumXY) - (sumX * sumY)) / denominator;
    }
}
