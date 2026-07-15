using TradingBot.Domain.Configuration;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Application.Futures;

/// <summary>
/// Fetches the live evidence <see cref="FuturesPreTradeRiskEngine.Evaluate"/> needs (the account
/// snapshot, position mode, and current mark price/funding rate) and combines it with
/// <see cref="SafetyCeilings.FuturesTradingPermitted"/> — the same "orchestrate the pure Domain
/// evaluator, never re-implement its logic" pattern <c>LiveGating.RolloutReadinessService</c> and
/// <c>Futures.FuturesTradingGateService</c> (stages 37/38) already established. No production code
/// calls this service yet; it exists for a future, separately-approved stage's futures
/// order-execution path to call before ever submitting an order.
/// </summary>
public sealed class FuturesRiskEvaluationService(
    IFuturesAccountClient accountClient, IFuturesMarkPriceClient markPriceClient, SafetyCeilings ceilings, FuturesRiskParameters parameters)
{
    public async Task<FuturesPreTradeRiskEvaluation> EvaluateAsync(
        FuturesOrderRequest request, SafetyState safetyState, Instant now, CancellationToken cancellationToken)
    {
        FuturesAccountSnapshot account = await accountClient.GetAccountSnapshotAsync(cancellationToken).ConfigureAwait(false);
        PositionMode positionMode = await accountClient.GetPositionModeAsync(cancellationToken).ConfigureAwait(false);
        MarkPriceSample markPrice = await markPriceClient.GetMarkPriceAsync(request.Symbol, cancellationToken).ConfigureAwait(false);

        var context = new FuturesPreTradeRiskContext(
            request, now, safetyState, ceilings.FuturesTradingPermitted, positionMode, parameters, account, markPrice);

        return FuturesPreTradeRiskEngine.Evaluate(context);
    }
}
