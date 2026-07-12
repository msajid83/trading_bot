using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

public static class LiquidityConcentrationCalculator
{
    public static LiquidityConcentration Calculate(IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));

        return new LiquidityConcentration(ComputeHhi(bids), ComputeHhi(asks));
    }

    private static decimal? ComputeHhi(IReadOnlyList<OrderBookLevel> levels)
    {
        decimal total = levels.Sum(l => l.Quantity);
        if (total == 0m)
        {
            return null;
        }

        decimal hhi = 0m;
        foreach (OrderBookLevel level in levels)
        {
            decimal share = level.Quantity / total;
            hhi += share * share;
        }

        return hhi;
    }
}
