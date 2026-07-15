using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Futures;

/// <summary>
/// The futures pre-trade risk engine — mirrors <c>Risk.PreTradeRiskEngine</c>'s shape (a static
/// evaluator that runs every named check unconditionally and collects every failing category, not
/// just the first) applied to the stage 39 objective's six named concepts: leverage caps,
/// liquidation distance, maintenance margin, reduce-only exits, funding-aware edge, and (via
/// <see cref="CheckPermission"/>, reusing <see cref="FuturesTradingGateEvaluator"/>'s required
/// margin type/position mode constants) the stage 38 hard gate. No production code calls this
/// engine yet — no futures order-execution path exists anywhere in this codebase — it exists as
/// the checkpoint a future, separately-approved stage's execution path must call first.
/// </summary>
/// <remarks>
/// <see cref="FuturesOrderRequest.ReduceOnly"/> is the "reduce-only exits" escape valve the
/// objective names: a reduce-only request is exempt from <see cref="CheckLeverage"/>,
/// <see cref="CheckLiquidationDistance"/>, and <see cref="CheckFundingAwareEdge"/> (which only
/// guard against taking on <em>new</em> risk), and is the one thing <see cref="CheckSafetyState"/>
/// and <see cref="CheckMaintenanceMargin"/> still permit when the platform is degraded or the
/// account's maintenance margin ratio is elevated — the mechanism that lets an operator exit a
/// position precisely when every other gate would otherwise block a new trade.
/// </remarks>
public static class FuturesPreTradeRiskEngine
{
    public static FuturesPreTradeRiskEvaluation Evaluate(FuturesPreTradeRiskContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        FuturesRiskCheckOutcome[] outcomes =
        [
            CheckPermission(context),
            CheckSafetyState(context),
            CheckLeverage(context),
            CheckLiquidationDistance(context),
            CheckMaintenanceMargin(context),
            CheckFundingAwareEdge(context),
        ];

        FuturesRiskCheckOutcome[] failures = [.. outcomes.Where(o => !o.Passed)];

        FuturesRiskDecision decision;
        if (failures.Length == 0)
        {
            decision = FuturesRiskDecision.Approve("All 6 futures pre-trade risk checks passed.", context.EvaluatedAtUtc);
        }
        else
        {
            IReadOnlyList<FuturesRiskRejectionReason> reasons = [.. failures.Select(f => f.Reason!.Value).Distinct()];
            string explanation = string.Join(" | ", failures.Select(f => $"{f.Kind}: {f.Explanation}"));
            decision = FuturesRiskDecision.Reject(reasons, explanation, context.EvaluatedAtUtc);
        }

        return new FuturesPreTradeRiskEvaluation(decision, outcomes);
    }

    private static FuturesRiskCheckOutcome CheckPermission(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.Permission;

        if (!context.FuturesTradingPermitted)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.FuturesTradingNotPermitted,
                "Futures trading is not permitted by the platform's safety ceilings.");
        }

        if (context.CurrentPositionMode != FuturesTradingGateEvaluator.RequiredPositionMode)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.PositionModeNotOneWay,
                $"Position mode must be {FuturesTradingGateEvaluator.RequiredPositionMode}; " +
                $"account is currently configured for {context.CurrentPositionMode}.");
        }

        if (context.Request.MarginType != FuturesTradingGateEvaluator.RequiredMarginType)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.MarginTypeNotIsolated,
                $"Requested margin type is {context.Request.MarginType}; only {FuturesTradingGateEvaluator.RequiredMarginType} is permitted.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, "Futures trading is permitted; position mode and requested margin type satisfy the platform's requirements.");
    }

    private static FuturesRiskCheckOutcome CheckSafetyState(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.SafetyState;

        if (context.SafetyState != SafetyState.Normal && !context.Request.ReduceOnly)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.ReduceOnlyRequired,
                $"Safety state is {context.SafetyState}, not Normal; only reduce-only orders are permitted.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, $"Safety state is {context.SafetyState}.");
    }

    private static FuturesRiskCheckOutcome CheckLeverage(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.Leverage;

        if (context.Request.ReduceOnly)
        {
            return FuturesRiskCheckOutcome.Pass(kind, "Reduce-only orders are exempt from the leverage cap.");
        }

        if (context.Request.Leverage > context.Parameters.MaxLeverage)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.ExceedsLeverageLimit,
                $"Requested leverage {context.Request.Leverage}x exceeds the maximum of {context.Parameters.MaxLeverage}x.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, $"Requested leverage {context.Request.Leverage}x is within the maximum of {context.Parameters.MaxLeverage}x.");
    }

    private static FuturesRiskCheckOutcome CheckLiquidationDistance(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.LiquidationDistance;

        if (context.Request.ReduceOnly)
        {
            return FuturesRiskCheckOutcome.Pass(kind, "Reduce-only orders are exempt from the liquidation-distance check.");
        }

        decimal liquidationPrice = FuturesLiquidationCalculator.EstimateLiquidationPrice(
            context.Request.ReferencePrice, context.Request.Leverage, context.Request.Side, context.Parameters.MaintenanceMarginRate.Value);
        decimal distance = FuturesLiquidationCalculator.EstimateLiquidationDistancePercent(context.Request.ReferencePrice, liquidationPrice);

        if (distance < context.Parameters.MinLiquidationDistancePercent.Value)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.LiquidationDistanceTooClose,
                $"Estimated liquidation distance {distance:P2} is below the minimum of {context.Parameters.MinLiquidationDistancePercent.Value:P2}.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, $"Estimated liquidation distance {distance:P2} clears the minimum.");
    }

    private static FuturesRiskCheckOutcome CheckMaintenanceMargin(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.MaintenanceMargin;

        if (context.Account is not { } account)
        {
            return FuturesRiskCheckOutcome.Fail(kind, FuturesRiskRejectionReason.DataUnavailable, "No account snapshot was supplied.");
        }

        decimal ratio = account.TotalMarginBalance > 0m ? account.TotalMaintMargin / account.TotalMarginBalance : 1m;

        if (ratio >= context.Parameters.MaxMaintenanceMarginRatio.Value && !context.Request.ReduceOnly)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.MaintenanceMarginBreach,
                $"Maintenance margin ratio {ratio:P2} is at or above the maximum of {context.Parameters.MaxMaintenanceMarginRatio.Value:P2}; " +
                "only reduce-only orders are permitted.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, $"Maintenance margin ratio {ratio:P2} is within tolerance.");
    }

    private static FuturesRiskCheckOutcome CheckFundingAwareEdge(FuturesPreTradeRiskContext context)
    {
        const FuturesRiskCheckKind kind = FuturesRiskCheckKind.FundingAwareEdge;

        if (context.Request.ReduceOnly)
        {
            return FuturesRiskCheckOutcome.Pass(kind, "Reduce-only orders are exempt from the funding-aware edge check.");
        }

        if (context.Request.ExpectedGrossEdgeBasisPoints is not { } grossEdge)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.DataUnavailable, "No expected gross edge was supplied to evaluate funding-adjusted profitability.");
        }

        if (context.MarkPrice is not { } markPrice)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.DataUnavailable, "No mark price was supplied to determine the current funding rate.");
        }

        decimal netEdge = FundingAwareEdgeCalculator.CalculateNetEdgeBasisPoints(
            grossEdge, markPrice.LastFundingRate, context.Request.ExpectedHoldingPeriods, context.Request.Side);

        if (netEdge <= context.Parameters.MinFundingAdjustedEdgeBasisPoints)
        {
            return FuturesRiskCheckOutcome.Fail(
                kind, FuturesRiskRejectionReason.NegativeFundingAdjustedEdge,
                $"Funding-adjusted net edge {netEdge:0.##}bps does not exceed the minimum of {context.Parameters.MinFundingAdjustedEdgeBasisPoints}bps.");
        }

        return FuturesRiskCheckOutcome.Pass(kind, $"Funding-adjusted net edge {netEdge:0.##}bps clears the minimum.");
    }
}
