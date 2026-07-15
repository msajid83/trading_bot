using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Futures;

/// <summary>
/// Estimates a USDS-M isolated-margin, one-way-mode position's liquidation price using Binance's
/// own published simplified formula. This is deliberately an approximation — it ignores trading
/// fees, any extra margin manually added to the position, and the real tiered maintenance-margin
/// schedule (a single flat rate is supplied by the caller instead, per
/// <see cref="FuturesRiskParameters.MaintenanceMarginRate"/>'s own doc comment) — never a
/// guarantee of the exact exchange-computed liquidation price, consistent with the master
/// prompt's "never claim guaranteed profit" spirit applied here to risk, not just reward.
/// </summary>
public static class FuturesLiquidationCalculator
{
    /// <summary>Long: <c>entryPrice * (1 - 1/leverage + maintenanceMarginRate)</c>.
    /// Short: <c>entryPrice * (1 + 1/leverage - maintenanceMarginRate)</c>.</summary>
    public static decimal EstimateLiquidationPrice(decimal entryPrice, int leverage, TradeSide side, decimal maintenanceMarginRate)
    {
        Guard.AgainstNegativeOrZero(entryPrice, nameof(entryPrice));
        Guard.AgainstNegativeOrZero(leverage, nameof(leverage));
        Guard.AgainstNegative(maintenanceMarginRate, nameof(maintenanceMarginRate));

        decimal inverseLeverage = 1m / leverage;

        return side == TradeSide.Buy
            ? entryPrice * (1m - inverseLeverage + maintenanceMarginRate)
            : entryPrice * (1m + inverseLeverage - maintenanceMarginRate);
    }

    /// <summary>The absolute distance between <paramref name="entryPrice"/> and
    /// <paramref name="liquidationPrice"/>, as a fraction of <paramref name="entryPrice"/>.</summary>
    public static decimal EstimateLiquidationDistancePercent(decimal entryPrice, decimal liquidationPrice)
    {
        Guard.AgainstNegativeOrZero(entryPrice, nameof(entryPrice));

        return Math.Abs(entryPrice - liquidationPrice) / entryPrice;
    }
}
