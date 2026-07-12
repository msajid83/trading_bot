using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Sizing;

/// <summary>
/// Determines the final executable quantity for a <see cref="TradeIntent"/> the risk engine
/// (stage 22) has already approved. <see cref="Determine"/> first computes a starting quantity
/// from exactly one of the four named sizing methods (fixed, equity-percent, fixed-fractional,
/// volatility), then runs that quantity through a single universal pipeline every method shares:
/// never exceed the strategy's own requested quantity, respect the safety-ceiling/policy notional
/// caps, respect portfolio/symbol/quote-asset/correlation exposure headroom, respect the
/// concurrent-open-position limit, and round to the exchange's own lot-size/notional filters.
/// This mirrors <c>Risk.PreTradeRiskEngine</c>'s shape — a pure <c>TradingBot.Domain</c>
/// computation over caller-supplied data, never fetching anything itself — but where the risk
/// engine answers "may this trade happen at all", this engine answers "how big, safely."
/// </summary>
/// <remarks>
/// Every input a specific method or limit requires rejects that computation closed when missing,
/// per the master prompt's "missing, stale, conflicting or delayed data must fail closed" rule —
/// for example, fixed-fractional sizing rejects outright if the intent carries no
/// <see cref="TradeIntent.StopLossPrice"/>, and the quote-asset exposure limit rejects if it is
/// configured but no <c>Exchange.ExchangeSymbolInfo</c> was supplied to resolve the quote asset.
/// The four exposure limits themselves are the deliberate exception to "fail closed when absent":
/// an unconfigured limit is simply not enforced, matching <c>Risk.TradingSchedule</c>'s own
/// permissive-by-default reasoning.
/// </remarks>
public static class PositionSizingEngine
{
    public static PositionSizingResult Determine(PositionSizingContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        PositionSizingMethod method = context.Parameters.Method;

        if (context.Intent.ReferencePrice is not { } referencePriceValueObject)
        {
            return PositionSizingResult.Reject(method, "Intent has no reference price to size against.");
        }

        decimal referencePrice = referencePriceValueObject.Value;
        decimal? rawQuantity = ComputeMethodQuantity(context, referencePrice, out string? failureReason);
        if (rawQuantity is not { } quantity || quantity <= 0m)
        {
            return PositionSizingResult.Reject(method, failureReason ?? "Sizing method produced a non-positive quantity.");
        }

        var limitingFactors = new List<string>();

        if (quantity > context.Intent.RequestedQuantity.Value)
        {
            quantity = context.Intent.RequestedQuantity.Value;
            limitingFactors.Add("Capped to the strategy's requested quantity.");
        }

        decimal maxCeilingNotional = Math.Min(context.Ceilings.MaxOrderNotional, context.Policy.MaxOrderNotional);
        if (quantity * referencePrice > maxCeilingNotional)
        {
            quantity = maxCeilingNotional / referencePrice;
            limitingFactors.Add($"Capped to the safety-ceiling/policy max order notional of {maxCeilingNotional}.");
        }

        IReadOnlyList<ExistingExposure> existing = context.OpenPositions ?? [];

        TryApplyExposureLimit(
            context.Parameters.MaxPortfolioExposurePercent, existing.Sum(e => e.NotionalValue),
            context.EquityQuoteValue, referencePrice, "portfolio exposure limit", ref quantity, limitingFactors);

        TryApplyExposureLimit(
            context.Parameters.MaxSymbolExposurePercent,
            existing.Where(e => e.Symbol == context.Intent.Symbol).Sum(e => e.NotionalValue),
            context.EquityQuoteValue, referencePrice, "symbol exposure limit", ref quantity, limitingFactors);

        if (context.Parameters.MaxQuoteAssetExposurePercent is { } maxQuoteAsset)
        {
            if (context.SymbolInfo is not { } quoteAssetSymbolInfo)
            {
                return PositionSizingResult.Reject(
                    method, "Quote-asset exposure limit is configured but no exchange symbol info was supplied to resolve the quote asset.");
            }

            decimal existingQuoteAsset = existing.Where(e => e.QuoteAsset == quoteAssetSymbolInfo.QuoteAsset).Sum(e => e.NotionalValue);
            TryApplyExposureLimit(
                maxQuoteAsset, existingQuoteAsset, context.EquityQuoteValue, referencePrice,
                "quote-asset exposure limit", ref quantity, limitingFactors);
        }

        if (context.Parameters.MaxCorrelatedExposurePercent is { } maxCorrelated && context.CorrelationGroup is { } group)
        {
            decimal existingCorrelated = existing.Where(e => e.CorrelationGroup == group).Sum(e => e.NotionalValue);
            TryApplyExposureLimit(
                maxCorrelated, existingCorrelated, context.EquityQuoteValue, referencePrice,
                "correlated-exposure limit", ref quantity, limitingFactors);
        }

        bool isNewSymbol = !existing.Any(e => e.Symbol == context.Intent.Symbol);
        if (isNewSymbol)
        {
            int distinctOpenSymbols = existing.Select(e => e.Symbol).Distinct().Count();
            if (distinctOpenSymbols >= context.Policy.MaxOpenPositions)
            {
                return PositionSizingResult.Reject(
                    method,
                    $"Concurrent open position count {distinctOpenSymbols} is at or above the configured maximum of " +
                    $"{context.Policy.MaxOpenPositions}.");
            }
        }

        if (quantity <= 0m)
        {
            return PositionSizingResult.Reject(method, "No exposure headroom remains for this trade.");
        }

        if (context.SymbolInfo?.LotSizeFilter is { } lotSizeFilter)
        {
            decimal preRoundingQuantity = quantity;
            quantity = RoundDownToStep(quantity, lotSizeFilter.MinQty, lotSizeFilter.StepSize);
            if (quantity < lotSizeFilter.MinQty)
            {
                return PositionSizingResult.Reject(
                    method, $"Rounded quantity is below the exchange minimum quantity of {lotSizeFilter.MinQty}.");
            }

            if (quantity != preRoundingQuantity)
            {
                limitingFactors.Add($"Rounded down to the exchange lot-size step of {lotSizeFilter.StepSize}.");
            }
        }

        decimal finalNotional = quantity * referencePrice;
        if (context.SymbolInfo?.NotionalFilter is { } notionalFilter && !notionalFilter.IsNotionalValid(finalNotional))
        {
            return PositionSizingResult.Reject(method, $"Final notional {finalNotional} violates the exchange's notional filter.");
        }

        if (quantity <= 0m)
        {
            return PositionSizingResult.Reject(method, "Final quantity rounded to zero.");
        }

        string explanation =
            $"Sized via {method} to {quantity} " +
            $"({(limitingFactors.Count == 0 ? "no limits applied" : string.Join("; ", limitingFactors))}).";

        return PositionSizingResult.Sized(Quantity.Create(quantity), method, limitingFactors, explanation);
    }

    private static bool TryApplyExposureLimit(
        Percentage? limit,
        decimal existingNotional,
        decimal equityQuoteValue,
        decimal referencePrice,
        string limitName,
        ref decimal quantity,
        List<string> limitingFactors)
    {
        if (limit is not { } configuredLimit)
        {
            return false;
        }

        decimal headroom = Math.Max(0m, (equityQuoteValue * configuredLimit.Value) - existingNotional);
        decimal notional = quantity * referencePrice;
        if (notional > headroom)
        {
            quantity = referencePrice > 0m ? headroom / referencePrice : 0m;
            limitingFactors.Add($"Capped by {limitName}.");
            return true;
        }

        return false;
    }

    private static decimal? ComputeMethodQuantity(PositionSizingContext context, decimal referencePrice, out string? failureReason)
    {
        failureReason = null;

        switch (context.Parameters.Method)
        {
            case PositionSizingMethod.Fixed:
                return context.Parameters.FixedQuantity;

            case PositionSizingMethod.EquityPercent:
            {
                decimal notional = context.EquityQuoteValue * context.Parameters.EquityPercent.Value;
                return notional / referencePrice;
            }

            case PositionSizingMethod.FixedFractional:
            {
                if (context.Intent.StopLossPrice is not { } stop)
                {
                    failureReason = "Fixed-fractional sizing requires the intent's StopLossPrice.";
                    return null;
                }

                decimal riskPerUnit = Math.Abs(referencePrice - stop.Value);
                if (riskPerUnit <= 0m)
                {
                    failureReason = "Stop-loss price implies zero risk distance from the reference price.";
                    return null;
                }

                decimal riskAmount = context.EquityQuoteValue * context.Policy.RiskPerTradePercent.Value;
                return riskAmount / riskPerUnit;
            }

            case PositionSizingMethod.Volatility:
            {
                if (context.AtrValue is not { } atr || atr <= 0m)
                {
                    failureReason = "Volatility sizing requires a positive ATR value.";
                    return null;
                }

                decimal riskPerUnit = atr * context.Parameters.VolatilityAtrMultiplier;
                if (riskPerUnit <= 0m)
                {
                    failureReason = "Volatility risk-per-unit resolved to zero.";
                    return null;
                }

                decimal riskAmount = context.EquityQuoteValue * context.Policy.RiskPerTradePercent.Value;
                return riskAmount / riskPerUnit;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(context), context.Parameters.Method, "Unknown sizing method.");
        }
    }

    private static decimal RoundDownToStep(decimal quantity, decimal minQty, decimal stepSize)
    {
        if (stepSize <= 0m)
        {
            return quantity;
        }

        decimal steps = Math.Floor((quantity - minQty) / stepSize);
        return steps < 0m ? quantity : minQty + (steps * stepSize);
    }
}
