using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Futures;

/// <summary>
/// The stage 38 objective's "margin/position-mode validation, isolated default and hard gating" in
/// one place: three independent conditions must all hold before any futures order could ever be
/// considered — <c>futuresTradingPermitted</c> (always <see langword="false"/> today;
/// see <c>Configuration.SafetyCeilings.FuturesTradingPermitted</c>'s own doc comment — futures
/// trading stays prohibited until a future stage explicitly implements and approves it), the
/// account's <see cref="PositionMode"/> must be <see cref="RequiredPositionMode"/>
/// (<see cref="Futures.PositionMode.OneWay"/>, since none of this platform's existing
/// <c>Domain.Risk</c>/<c>Domain.Sizing</c> engines reason about simultaneous long/short positions
/// on the same symbol), and every currently-open position must use
/// <see cref="RequiredMarginType"/> (<see cref="Futures.MarginType.Isolated"/>, so one position's
/// losses can never draw down margin backing an unrelated position). No production code path in
/// this codebase currently calls this evaluator with real evidence — there is no futures
/// order-execution client anywhere (see ADR 0039) — so today it exists purely as the checkpoint a
/// future stage's order-execution coordinator must call before ever submitting a futures order,
/// the same way <c>Execution.OrderExecutionCoordinator.SubmitAsync</c> already requires
/// <c>TradeIntentState.Approved</c> before calling into its gateway client.
/// </summary>
public static class FuturesTradingGateEvaluator
{
    public static readonly MarginType RequiredMarginType = MarginType.Isolated;

    public static readonly PositionMode RequiredPositionMode = PositionMode.OneWay;

    public static FuturesTradingGateResult Evaluate(
        bool futuresTradingPermitted, PositionMode currentPositionMode, IReadOnlyList<FuturesPosition> currentPositions)
    {
        Guard.AgainstNull(currentPositions, nameof(currentPositions));

        var reasons = new List<string>();

        if (!futuresTradingPermitted)
        {
            reasons.Add("Futures trading is not permitted by the platform's safety ceilings.");
        }

        if (currentPositionMode != RequiredPositionMode)
        {
            reasons.Add($"Position mode must be {RequiredPositionMode}; account is currently configured for {currentPositionMode}.");
        }

        foreach (FuturesPosition position in currentPositions)
        {
            if (!position.IsFlat && position.MarginType != RequiredMarginType)
            {
                reasons.Add($"Position {position.Symbol} uses {position.MarginType} margin; only {RequiredMarginType} margin is permitted.");
            }
        }

        return new FuturesTradingGateResult(reasons.Count == 0, reasons);
    }
}
