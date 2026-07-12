using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Sizing;

/// <summary>
/// Configuration for one <see cref="PositionSizingEngine.Determine"/> call: which
/// <see cref="PositionSizingMethod"/> to use, that method's own tuning knob, and the four
/// exposure limits stage 23 names (portfolio, symbol, quote-asset, correlation). Each exposure
/// limit is independently optional (<see langword="null"/> means "not enforced") — unlike
/// <c>Risk.PreTradeRiskContext</c>, an unconfigured exposure limit is not itself evidence of an
/// unsafe condition, the same reasoning <c>Risk.TradingSchedule.Unrestricted</c> already
/// established for an unconfigured trading schedule.
/// </summary>
public sealed record PositionSizingParameters
{
    private PositionSizingParameters(
        PositionSizingMethod method,
        decimal fixedQuantity,
        Percentage equityPercent,
        decimal volatilityAtrMultiplier,
        Percentage? maxPortfolioExposurePercent,
        Percentage? maxSymbolExposurePercent,
        Percentage? maxQuoteAssetExposurePercent,
        Percentage? maxCorrelatedExposurePercent)
    {
        Method = method;
        FixedQuantity = fixedQuantity;
        EquityPercent = equityPercent;
        VolatilityAtrMultiplier = volatilityAtrMultiplier;
        MaxPortfolioExposurePercent = maxPortfolioExposurePercent;
        MaxSymbolExposurePercent = maxSymbolExposurePercent;
        MaxQuoteAssetExposurePercent = maxQuoteAssetExposurePercent;
        MaxCorrelatedExposurePercent = maxCorrelatedExposurePercent;
    }

    public PositionSizingMethod Method { get; }

    /// <summary>Only meaningful when <see cref="Method"/> is <see cref="PositionSizingMethod.Fixed"/>.</summary>
    public decimal FixedQuantity { get; }

    /// <summary>Only meaningful when <see cref="Method"/> is <see cref="PositionSizingMethod.EquityPercent"/>.</summary>
    public Percentage EquityPercent { get; }

    /// <summary>Only meaningful when <see cref="Method"/> is <see cref="PositionSizingMethod.Volatility"/>.</summary>
    public decimal VolatilityAtrMultiplier { get; }

    /// <summary>Cap on total notional exposure across every open position, as a fraction of
    /// equity. <see langword="null"/> means not enforced.</summary>
    public Percentage? MaxPortfolioExposurePercent { get; }

    /// <summary>Cap on notional exposure to a single symbol, as a fraction of equity.</summary>
    public Percentage? MaxSymbolExposurePercent { get; }

    /// <summary>Cap on notional exposure denominated in one quote asset, as a fraction of equity.</summary>
    public Percentage? MaxQuoteAssetExposurePercent { get; }

    /// <summary>Cap on combined notional exposure to symbols sharing the trade's correlation
    /// group, as a fraction of equity. Only enforced when the trade is actually assigned a
    /// correlation group — see <see cref="PositionSizingContext.CorrelationGroup"/>.</summary>
    public Percentage? MaxCorrelatedExposurePercent { get; }

    public static PositionSizingParameters Create(
        PositionSizingMethod method,
        decimal fixedQuantity = 0m,
        Percentage? equityPercent = null,
        decimal volatilityAtrMultiplier = 0m,
        Percentage? maxPortfolioExposurePercent = null,
        Percentage? maxSymbolExposurePercent = null,
        Percentage? maxQuoteAssetExposurePercent = null,
        Percentage? maxCorrelatedExposurePercent = null)
    {
        Percentage resolvedEquityPercent = equityPercent ?? Percentage.Create(0m);

        if (method == PositionSizingMethod.Fixed)
        {
            Guard.AgainstNegativeOrZero(fixedQuantity, nameof(fixedQuantity));
        }

        if (method == PositionSizingMethod.EquityPercent && resolvedEquityPercent.Value <= 0m)
        {
            throw new ArgumentException("equityPercent must be positive when method is EquityPercent.", nameof(equityPercent));
        }

        if (method == PositionSizingMethod.Volatility)
        {
            Guard.AgainstNegativeOrZero(volatilityAtrMultiplier, nameof(volatilityAtrMultiplier));
        }

        return new PositionSizingParameters(
            method,
            fixedQuantity,
            resolvedEquityPercent,
            volatilityAtrMultiplier,
            maxPortfolioExposurePercent,
            maxSymbolExposurePercent,
            maxQuoteAssetExposurePercent,
            maxCorrelatedExposurePercent);
    }
}
