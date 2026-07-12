using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// Estimates the price impact of a hypothetical market order by walking the book level by level
/// from the touch, accumulating quantity until the requested amount is filled or the book runs
/// out. Pass a book's <c>Asks</c> to estimate a market buy, or its <c>Bids</c> to estimate a
/// market sell — the levels list itself determines which side is being consumed.
/// </summary>
public static class SlippageEstimator
{
    public static SlippageEstimate Estimate(IReadOnlyList<OrderBookLevel> levels, decimal quantity)
    {
        Guard.AgainstNull(levels, nameof(levels));
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));

        if (levels.Count == 0)
        {
            return new SlippageEstimate(quantity, 0m, 0m, 0m, IsFullyFilled: false);
        }

        decimal referencePrice = levels[0].Price;
        decimal remaining = quantity;
        decimal filled = 0m;
        decimal notional = 0m;

        foreach (OrderBookLevel level in levels)
        {
            if (remaining <= 0m)
            {
                break;
            }

            decimal take = Math.Min(remaining, level.Quantity);
            filled += take;
            notional += take * level.Price;
            remaining -= take;
        }

        bool isFullyFilled = remaining <= 0m;
        decimal averagePrice = filled == 0m ? 0m : notional / filled;
        decimal slippageBasisPoints = filled == 0m ? 0m : Math.Abs(averagePrice - referencePrice) / referencePrice * 10000m;

        return new SlippageEstimate(quantity, filled, averagePrice, slippageBasisPoints, isFullyFilled);
    }
}
