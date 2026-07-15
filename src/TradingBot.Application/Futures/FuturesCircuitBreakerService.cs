using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Application.Futures;

/// <summary>Fetches the live account snapshot <see cref="FuturesCircuitBreakerEngine.Evaluate"/>
/// needs and runs it, optionally driving a supplied <see cref="SafetyStateMachine"/>. No
/// production code calls this service on a schedule yet — unlike stage 36/37's monitors, there is
/// no futures position feed to react to until a future stage builds one; this is registered for
/// on-demand use (e.g. by tests, or a future hosted service) the same way stage 38's
/// <c>FuturesTradingGateService</c> is.</summary>
public sealed class FuturesCircuitBreakerService(IFuturesAccountClient accountClient, FuturesCircuitBreakerParameters parameters)
{
    public async Task<FuturesCircuitBreakerEvaluation> EvaluateAsync(
        Instant now, SafetyStateMachine? safetyMachine, CancellationToken cancellationToken)
    {
        FuturesAccountSnapshot account = await accountClient.GetAccountSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var context = new FuturesCircuitBreakerContext(account, now, parameters, safetyMachine);

        return FuturesCircuitBreakerEngine.Evaluate(context);
    }
}
