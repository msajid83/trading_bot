using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// Flags a level as a "wall" when its quantity is at least <c>sizeMultiplier</c> times the average
/// quantity of every other level on the same side — an outlier test against its own side's context
/// rather than a fixed absolute size, so the same detector works unmodified across symbols at
/// wildly different liquidity scales.
/// </summary>
public static class OrderBookWallDetector
{
    public static IReadOnlyList<OrderBookWall> Detect(IReadOnlyList<OrderBookLevel> levels, OrderBookSide side, decimal sizeMultiplier = 3m)
    {
        Guard.AgainstNull(levels, nameof(levels));
        Guard.AgainstNegativeOrZero(sizeMultiplier, nameof(sizeMultiplier));

        if (levels.Count < 2)
        {
            return [];
        }

        decimal bestPrice = levels[0].Price;
        List<OrderBookWall> result = [];

        for (int i = 0; i < levels.Count; i++)
        {
            decimal averageOfOthers = AverageExcluding(levels, i);

            if (averageOfOthers > 0m && levels[i].Quantity >= sizeMultiplier * averageOfOthers)
            {
                decimal distance = side == OrderBookSide.Bid ? bestPrice - levels[i].Price : levels[i].Price - bestPrice;
                result.Add(new OrderBookWall(levels[i].Price, levels[i].Quantity, side, distance));
            }
        }

        return result;
    }

    private static decimal AverageExcluding(IReadOnlyList<OrderBookLevel> levels, int excludeIndex)
    {
        decimal sum = 0m;
        int count = 0;

        for (int i = 0; i < levels.Count; i++)
        {
            if (i == excludeIndex)
            {
                continue;
            }

            sum += levels[i].Quantity;
            count++;
        }

        return count == 0 ? 0m : sum / count;
    }
}
