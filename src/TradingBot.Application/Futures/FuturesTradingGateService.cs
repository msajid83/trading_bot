using TradingBot.Domain.Configuration;
using TradingBot.Domain.Futures;

namespace TradingBot.Application.Futures;

/// <summary>
/// Fetches the live evidence <see cref="FuturesTradingGateEvaluator.Evaluate"/> needs (the
/// account's current position mode and open positions, via <see cref="IFuturesAccountClient"/>)
/// and combines it with <see cref="SafetyCeilings.FuturesTradingPermitted"/> — the same
/// "orchestrate calling the pure Domain evaluator, never re-implement its logic" pattern
/// <c>LiveGating.RolloutReadinessService</c> already established. No production code calls this
/// service yet; it exists as the checkpoint a future stage's futures order-execution path must
/// call before ever submitting an order.
/// </summary>
public sealed class FuturesTradingGateService(IFuturesAccountClient accountClient, SafetyCeilings ceilings)
{
    public async Task<FuturesTradingGateResult> EvaluateAsync(CancellationToken cancellationToken)
    {
        FuturesAccountSnapshot snapshot = await accountClient.GetAccountSnapshotAsync(cancellationToken).ConfigureAwait(false);
        PositionMode positionMode = await accountClient.GetPositionModeAsync(cancellationToken).ConfigureAwait(false);

        return FuturesTradingGateEvaluator.Evaluate(ceilings.FuturesTradingPermitted, positionMode, snapshot.Positions);
    }
}
