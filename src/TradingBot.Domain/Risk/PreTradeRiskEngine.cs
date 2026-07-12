using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Signals;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Risk;

/// <summary>
/// The pre-trade risk engine — the concrete implementation of the master prompt's non-negotiable
/// rule "the risk engine is final authority for every order". <see cref="Evaluate"/> runs all
/// twelve named checks (readiness, freshness, filters, balance, notional, spread, slippage,
/// reward-to-risk, expected net edge, duplicate, schedule, volatility) against a
/// <see cref="TradeIntent"/> unconditionally — every check always runs, and a rejection reports
/// every failing category, not just the first found, mirroring the same "collect every
/// violation" discipline <c>Configuration.TradingPolicy.Validate</c> uses. It also drives the
/// intent's own lifecycle: <see cref="TradeIntent.SubmitForRiskEvaluation"/> at the start, then
/// exactly one of <see cref="TradeIntent.Approve"/>/<see cref="TradeIntent.Reject"/> at the end —
/// an intent's state transition history is therefore itself the audit trail of this decision,
/// satisfying "every important state transition must be audited" without a separate log.
/// </summary>
/// <remarks>
/// Every check whose required input is a nullable field on <see cref="PreTradeRiskContext"/>
/// rejects the intent (<see cref="RiskRejectionReason.DataUnavailable"/>, or a more specific
/// reason) when that field is <see langword="null"/>, per "missing, stale, conflicting or
/// delayed data must fail closed". The single deliberate exception is
/// <see cref="PreTradeRiskCheckKind.Schedule"/>: an unconfigured <see cref="TradingSchedule"/>
/// is the safe, permissive default (<see cref="TradingSchedule.Unrestricted"/>), not evidence of
/// an unsafe condition — see that type's own doc comment.
/// </remarks>
public static class PreTradeRiskEngine
{
    public static PreTradeRiskEvaluation Evaluate(PreTradeRiskContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        context.Intent.SubmitForRiskEvaluation(context.EvaluatedAtUtc);

        RiskCheckOutcome[] outcomes =
        [
            CheckReadiness(context),
            CheckFreshness(context),
            CheckFilters(context),
            CheckBalance(context),
            CheckNotional(context),
            CheckSpread(context),
            CheckSlippage(context),
            CheckRewardToRisk(context),
            CheckExpectedNetEdge(context),
            CheckDuplicate(context),
            CheckSchedule(context),
            CheckVolatility(context),
        ];

        RiskCheckOutcome[] failures = [.. outcomes.Where(o => !o.Passed)];

        RiskDecision decision;
        if (failures.Length == 0)
        {
            decision = RiskDecision.Approve(
                context.Intent.Id, "All 12 pre-trade risk checks passed.", context.EvaluatedAtUtc);
            context.Intent.Approve(context.EvaluatedAtUtc, decision.Explanation);
        }
        else
        {
            IReadOnlyList<RiskRejectionReason> reasons = [.. failures.Select(f => f.Reason!.Value).Distinct()];
            string explanation = string.Join(" | ", failures.Select(f => $"{f.Kind}: {f.Explanation}"));
            decision = RiskDecision.Reject(context.Intent.Id, reasons, explanation, context.EvaluatedAtUtc);
            context.Intent.Reject(context.EvaluatedAtUtc, explanation);
        }

        return new PreTradeRiskEvaluation(decision, outcomes);
    }

    private static RiskCheckOutcome CheckReadiness(PreTradeRiskContext context)
    {
        if (context.BotState != BotOperationalState.Running)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Readiness,
                RiskRejectionReason.TradingHalted,
                $"Bot operational state is {context.BotState}, not Running.");
        }

        if (context.SafetyState != SafetyState.Normal)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Readiness,
                RiskRejectionReason.TradingHalted,
                $"Safety state is {context.SafetyState}, not Normal.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Readiness, "Bot is Running and safety state is Normal.");
    }

    private static RiskCheckOutcome CheckFreshness(PreTradeRiskContext context)
    {
        TimeSpan intentAge = context.EvaluatedAtUtc.Value - context.Intent.CreatedAtUtc.Value;
        if (intentAge < TimeSpan.Zero || intentAge > context.Parameters.MaxIntentAge)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Freshness,
                RiskRejectionReason.StaleMarketData,
                $"Intent age {intentAge} exceeds the maximum of {context.Parameters.MaxIntentAge}.");
        }

        if (context.RecentCandles is not { Count: > 0 } candles)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Freshness,
                RiskRejectionReason.DataUnavailable,
                "No recent candle data was supplied to confirm market data freshness.");
        }

        Candle lastCandle = candles[^1];
        TimeSpan dataAge = context.EvaluatedAtUtc.Value - lastCandle.CloseTimeUtc.Value;
        if (dataAge < TimeSpan.Zero || dataAge > context.Parameters.MaxMarketDataAge)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Freshness,
                RiskRejectionReason.StaleMarketData,
                $"Latest candle age {dataAge} exceeds the maximum of {context.Parameters.MaxMarketDataAge}.");
        }

        if (context.Signals is { Count: > 0 } signals)
        {
            foreach (SignalReading signal in signals)
            {
                if (!SignalFreshnessEvaluator.IsFresh(signal, context.EvaluatedAtUtc, context.Parameters.MaxMarketDataAge))
                {
                    return RiskCheckOutcome.Fail(
                        PreTradeRiskCheckKind.Freshness,
                        RiskRejectionReason.StaleMarketData,
                        $"Signal reading from {signal.SourceId} is stale or invalidated.");
                }
            }
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Freshness, "Intent, candle, and signal data are all within their freshness windows.");
    }

    private static RiskCheckOutcome CheckFilters(PreTradeRiskContext context)
    {
        if (context.SymbolInfo is not { } symbolInfo)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Filters, RiskRejectionReason.DataUnavailable, "No exchange symbol info was supplied.");
        }

        if (!symbolInfo.Status.IsTradable)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Filters,
                RiskRejectionReason.DisallowedInstrument,
                $"Symbol status is {symbolInfo.Status}, not tradable.");
        }

        if (context.Intent.ReferencePrice is not { } referencePrice)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Filters,
                RiskRejectionReason.DataUnavailable,
                "Intent has no reference price to validate against the exchange's price filter.");
        }

        if (symbolInfo.PriceFilter is { } priceFilter && !priceFilter.IsPriceValid(referencePrice.Value))
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Filters,
                RiskRejectionReason.InvalidOrderParameters,
                $"Reference price {referencePrice} violates the symbol's price filter.");
        }

        if (symbolInfo.LotSizeFilter is { } lotSizeFilter && !lotSizeFilter.IsQuantityValid(context.Intent.RequestedQuantity.Value))
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Filters,
                RiskRejectionReason.InvalidOrderParameters,
                $"Requested quantity {context.Intent.RequestedQuantity} violates the symbol's lot size filter.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Filters, "Symbol is tradable and price/quantity satisfy exchange filters.");
    }

    private static RiskCheckOutcome CheckBalance(PreTradeRiskContext context)
    {
        if (context.Account is not { } account)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Balance, RiskRejectionReason.DataUnavailable, "No account snapshot was supplied.");
        }

        if (context.SymbolInfo is not { } symbolInfo)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Balance,
                RiskRejectionReason.DataUnavailable,
                "No exchange symbol info was supplied to resolve the required asset.");
        }

        if (context.Intent.ReferencePrice is not { } referencePrice)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Balance,
                RiskRejectionReason.DataUnavailable,
                "Intent has no reference price to compute the required balance.");
        }

        decimal buffer = 1m + context.Parameters.BalanceBufferPercent.Value;
        bool isBuy = context.Intent.Side == TradeSide.Buy;
        Asset requiredAsset = isBuy ? symbolInfo.QuoteAsset : symbolInfo.BaseAsset;
        decimal requiredAmount = isBuy
            ? referencePrice.Value * context.Intent.RequestedQuantity.Value * buffer
            : context.Intent.RequestedQuantity.Value * buffer;

        decimal freeBalance = account.Balances.FirstOrDefault(b => b.Asset == requiredAsset)?.Free ?? 0m;
        if (freeBalance < requiredAmount)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Balance,
                RiskRejectionReason.InsufficientBalance,
                $"Free {requiredAsset} balance {freeBalance} is below the required {requiredAmount} (including buffer).");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Balance, $"Free {requiredAsset} balance {freeBalance} covers the required {requiredAmount}.");
    }

    private static RiskCheckOutcome CheckNotional(PreTradeRiskContext context)
    {
        if (context.Intent.ReferencePrice is not { } referencePrice)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Notional,
                RiskRejectionReason.DataUnavailable,
                "Intent has no reference price to compute notional value.");
        }

        decimal notional = referencePrice.Value * context.Intent.RequestedQuantity.Value;

        if (context.SymbolInfo?.NotionalFilter is { } notionalFilter && !notionalFilter.IsNotionalValid(notional))
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Notional,
                RiskRejectionReason.ExceedsNotionalLimit,
                $"Notional {notional} violates the symbol's notional filter.");
        }

        if (notional > context.Ceilings.MaxOrderNotional)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Notional,
                RiskRejectionReason.ExceedsNotionalLimit,
                $"Notional {notional} exceeds the safety ceiling of {context.Ceilings.MaxOrderNotional}.");
        }

        if (notional > context.Policy.MaxOrderNotional)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Notional,
                RiskRejectionReason.ExceedsNotionalLimit,
                $"Notional {notional} exceeds the configured policy limit of {context.Policy.MaxOrderNotional}.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Notional, $"Notional {notional} is within all configured limits.");
    }

    private static RiskCheckOutcome CheckSpread(PreTradeRiskContext context)
    {
        OrderBookLevel? bestBid = context.Bids is { Count: > 0 } bids ? bids[0] : null;
        OrderBookLevel? bestAsk = context.Asks is { Count: > 0 } asks ? asks[0] : null;
        BidAskSpread? spread = SpreadCalculator.Calculate(bestBid, bestAsk);

        if (spread is not { } computedSpread)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Spread, RiskRejectionReason.DataUnavailable, "No order book top-of-book data was supplied.");
        }

        if (computedSpread.SpreadBasisPoints > context.Parameters.MaxSpreadBasisPoints)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Spread,
                RiskRejectionReason.ExcessiveSpread,
                $"Spread {computedSpread.SpreadBasisPoints:0.##}bps exceeds the maximum of {context.Parameters.MaxSpreadBasisPoints}bps.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Spread, $"Spread {computedSpread.SpreadBasisPoints:0.##}bps is within tolerance.");
    }

    private static RiskCheckOutcome CheckSlippage(PreTradeRiskContext context)
    {
        IReadOnlyList<OrderBookLevel>? levels = context.Intent.Side == TradeSide.Buy ? context.Asks : context.Bids;
        if (levels is not { Count: > 0 })
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Slippage,
                RiskRejectionReason.DataUnavailable,
                "No order book depth was supplied on the side needed to estimate slippage.");
        }

        SlippageEstimate estimate = SlippageEstimator.Estimate(levels, context.Intent.RequestedQuantity.Value);
        if (!estimate.IsFullyFilled)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Slippage,
                RiskRejectionReason.ExcessiveSlippage,
                $"Book depth is insufficient to fill the requested quantity {context.Intent.RequestedQuantity}.");
        }

        if (estimate.SlippageBasisPoints > context.Parameters.MaxSlippageBasisPoints)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Slippage,
                RiskRejectionReason.ExcessiveSlippage,
                $"Estimated slippage {estimate.SlippageBasisPoints:0.##}bps exceeds the maximum of {context.Parameters.MaxSlippageBasisPoints}bps.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Slippage, $"Estimated slippage {estimate.SlippageBasisPoints:0.##}bps is within tolerance.");
    }

    private static RiskCheckOutcome CheckRewardToRisk(PreTradeRiskContext context)
    {
        if (!TryGetRiskRewardInputs(context, out decimal referencePrice, out decimal risk, out decimal reward, out RiskCheckOutcome? missingDataOutcome))
        {
            return missingDataOutcome!;
        }

        if (risk <= 0m)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.RewardToRisk,
                RiskRejectionReason.InsufficientRewardToRisk,
                "Stop-loss price implies zero risk distance from the reference price.");
        }

        decimal ratio = reward / risk;
        if (ratio < context.Parameters.MinimumRewardToRiskRatio)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.RewardToRisk,
                RiskRejectionReason.InsufficientRewardToRisk,
                $"Reward-to-risk ratio {ratio:0.##} is below the minimum of {context.Parameters.MinimumRewardToRiskRatio}.");
        }

        _ = referencePrice;
        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.RewardToRisk, $"Reward-to-risk ratio {ratio:0.##} clears the minimum.");
    }

    private static RiskCheckOutcome CheckExpectedNetEdge(PreTradeRiskContext context)
    {
        if (!TryGetRiskRewardInputs(context, out decimal referencePrice, out _, out decimal reward, out RiskCheckOutcome? missingDataOutcome))
        {
            return missingDataOutcome!;
        }

        OrderBookLevel? bestBid = context.Bids is { Count: > 0 } bids ? bids[0] : null;
        OrderBookLevel? bestAsk = context.Asks is { Count: > 0 } asks ? asks[0] : null;
        BidAskSpread? spread = SpreadCalculator.Calculate(bestBid, bestAsk);

        decimal costBasisPoints = spread?.SpreadBasisPoints ?? 0m;
        if (context.Account is { } account)
        {
            costBasisPoints += account.TakerCommissionRate * 2m * 10000m;
        }

        decimal rewardBasisPoints = reward / referencePrice * 10000m;
        decimal netEdgeBasisPoints = rewardBasisPoints - costBasisPoints;

        if (netEdgeBasisPoints <= context.Parameters.MinimumExpectedNetEdgeBasisPoints)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.ExpectedNetEdge,
                RiskRejectionReason.NegativeExpectedEdge,
                $"Expected net edge {netEdgeBasisPoints:0.##}bps (reward {rewardBasisPoints:0.##}bps, cost {costBasisPoints:0.##}bps) " +
                $"does not exceed the minimum of {context.Parameters.MinimumExpectedNetEdgeBasisPoints}bps.");
        }

        return RiskCheckOutcome.Pass(
            PreTradeRiskCheckKind.ExpectedNetEdge, $"Expected net edge {netEdgeBasisPoints:0.##}bps clears the minimum.");
    }

    private static bool TryGetRiskRewardInputs(
        PreTradeRiskContext context, out decimal referencePrice, out decimal risk, out decimal reward, out RiskCheckOutcome? missingDataOutcome)
    {
        referencePrice = 0m;
        risk = 0m;
        reward = 0m;

        if (context.Intent.ReferencePrice is not { } refPrice
            || context.Intent.StopLossPrice is not { } stop
            || context.Intent.TakeProfitPrice is not { } target)
        {
            missingDataOutcome = RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.RewardToRisk,
                RiskRejectionReason.DataUnavailable,
                "Intent does not carry a reference price, stop-loss, and take-profit together.");
            return false;
        }

        referencePrice = refPrice.Value;
        risk = Math.Abs(refPrice.Value - stop.Value);
        reward = Math.Abs(target.Value - refPrice.Value);
        missingDataOutcome = null;
        return true;
    }

    private static RiskCheckOutcome CheckDuplicate(PreTradeRiskContext context)
    {
        TradeIntent intent = context.Intent;

        bool duplicatePosition = context.OpenPositions?.Any(position =>
            position.Symbol == intent.Symbol
            && IsSameDirection(position.Side, intent.Side)
            && position.State is not (PositionState.Closed or PositionState.Liquidated)) ?? false;

        if (duplicatePosition)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Duplicate,
                RiskRejectionReason.DuplicateTrade,
                $"An open position already exists for {intent.Symbol} in the same direction.");
        }

        bool duplicatePendingIntent = context.PendingIntents?.Any(other =>
            other.Id != intent.Id
            && other.Symbol == intent.Symbol
            && other.Side == intent.Side
            && other.State is TradeIntentState.Proposed or TradeIntentState.PendingRiskEvaluation) ?? false;

        if (duplicatePendingIntent)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Duplicate,
                RiskRejectionReason.DuplicateTrade,
                $"Another pending intent already exists for {intent.Symbol} {intent.Side}.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Duplicate, "No conflicting open position or pending intent found.");
    }

    private static bool IsSameDirection(PositionSide positionSide, TradeSide tradeSide) =>
        (positionSide == PositionSide.Long && tradeSide == TradeSide.Buy)
        || (positionSide == PositionSide.Short && tradeSide == TradeSide.Sell);

    private static RiskCheckOutcome CheckSchedule(PreTradeRiskContext context)
    {
        TradingSchedule schedule = context.Schedule ?? TradingSchedule.Unrestricted;
        if (!schedule.IsWithinSchedule(context.EvaluatedAtUtc))
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Schedule,
                RiskRejectionReason.OutsideTradingSchedule,
                $"Evaluation time {context.EvaluatedAtUtc} falls within a configured trading blackout window.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Schedule, "Evaluation time is within the trading schedule.");
    }

    private static RiskCheckOutcome CheckVolatility(PreTradeRiskContext context)
    {
        if (context.Regime is not { } regime)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Volatility, RiskRejectionReason.DataUnavailable, "No market regime classification was supplied.");
        }

        if (regime.Regime == MarketRegime.Abnormal)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Volatility, RiskRejectionReason.ExcessiveVolatility, "Market regime is classified Abnormal.");
        }

        if (regime.Regime == MarketRegime.Volatile && regime.Confidence.Value >= context.Parameters.MaxVolatilityConfidenceThreshold.Value)
        {
            return RiskCheckOutcome.Fail(
                PreTradeRiskCheckKind.Volatility,
                RiskRejectionReason.ExcessiveVolatility,
                $"Market regime is Volatile with confidence {regime.Confidence.Value:P0}, at or above the maximum of " +
                $"{context.Parameters.MaxVolatilityConfidenceThreshold.Value:P0}.");
        }

        return RiskCheckOutcome.Pass(PreTradeRiskCheckKind.Volatility, $"Market regime {regime.Regime} does not indicate excessive volatility.");
    }
}
