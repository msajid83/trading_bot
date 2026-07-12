using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.PaperTrading;

/// <summary>
/// Shadow-mode decisioning: runs a <see cref="TradeIntent"/> through the exact same
/// <see cref="Risk.PreTradeRiskEngine"/> and <see cref="Sizing.PositionSizingEngine"/> pipeline a
/// live order would go through — unlike <see cref="PaperTradingEngine"/> and
/// <c>Backtesting.BacktestEngine</c>, which both deliberately bypass pre-trade risk (see their own
/// doc comments), shadow mode's entire purpose is proving that real pipeline behaves correctly
/// against live conditions before a strategy is trusted with real capital. Nothing here ever
/// constructs an <c>Orders.Order</c>, calls <c>Application.Execution.IOrderGatewayClient</c>, or
/// mutates a <see cref="SimulatedLedger"/> — the record returned is read-only evidence, never an
/// instruction to act.
/// </summary>
public static class ShadowDecisionEngine
{
    /// <summary><paramref name="referencePrice"/> and <paramref name="executionConfig"/> are both
    /// optional; when either is omitted, <see cref="ShadowDecisionRecord.HypotheticalFillPrice"/>
    /// stays <see langword="null"/> rather than guessing at a fill.</summary>
    public static ShadowDecisionRecord Evaluate(
        PreTradeRiskContext riskContext, decimal equityQuoteValue, TradingPolicy policy, SafetyCeilings ceilings,
        PositionSizingParameters sizingParameters, decimal? referencePrice = null, SimulatedExecutionConfig? executionConfig = null)
    {
        Guard.AgainstNull(riskContext, nameof(riskContext));

        PreTradeRiskEvaluation riskEvaluation = PreTradeRiskEngine.Evaluate(riskContext);

        if (riskEvaluation.Decision.Outcome == RiskDecisionOutcome.Rejected)
        {
            return new ShadowDecisionRecord(riskContext.EvaluatedAtUtc, riskContext.Intent, riskEvaluation, null, null);
        }

        var sizingContext = new PositionSizingContext(riskContext.Intent, equityQuoteValue, policy, ceilings, sizingParameters, riskContext.SymbolInfo);
        PositionSizingResult sizingResult = PositionSizingEngine.Determine(sizingContext);

        decimal? hypotheticalFillPrice = !sizingResult.IsRejected && referencePrice is { } price && executionConfig is { } config
            ? ExecutionSimulator.SimulateFillPrice(price, riskContext.Intent.Side, config)
            : null;

        return new ShadowDecisionRecord(riskContext.EvaluatedAtUtc, riskContext.Intent, riskEvaluation, sizingResult, hypotheticalFillPrice);
    }
}
