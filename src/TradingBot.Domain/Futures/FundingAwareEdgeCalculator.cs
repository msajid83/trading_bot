using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Futures;

/// <summary>
/// Adjusts a strategy's raw expected edge for the funding cost a futures position will actually
/// accrue over its expected holding period — the stage 39 objective's "funding-aware edge." A
/// simple additive model (funding rate × holding periods, no compounding) is used deliberately:
/// funding settles every 8 hours at a typically small rate, so compounding error over a realistic
/// holding period is negligible next to the precision this estimate is used at. A positive
/// funding rate means longs pay shorts; <see cref="EstimateFundingCostBasisPoints"/> returns a
/// positive cost for the side that pays and a negative cost (a rebate, improving edge) for the
/// side that receives.
/// </summary>
public static class FundingAwareEdgeCalculator
{
    public static decimal EstimateFundingCostBasisPoints(decimal fundingRate, int holdingPeriods, TradeSide side)
    {
        Guard.AgainstNegativeOrZero(holdingPeriods, nameof(holdingPeriods));

        decimal totalFundingRate = fundingRate * holdingPeriods;
        decimal costForSide = side == TradeSide.Buy ? totalFundingRate : -totalFundingRate;

        return costForSide * 10_000m;
    }

    public static decimal CalculateNetEdgeBasisPoints(decimal grossEdgeBasisPoints, decimal fundingRate, int holdingPeriods, TradeSide side)
    {
        decimal fundingCostBasisPoints = EstimateFundingCostBasisPoints(fundingRate, holdingPeriods, side);
        return grossEdgeBasisPoints - fundingCostBasisPoints;
    }
}
