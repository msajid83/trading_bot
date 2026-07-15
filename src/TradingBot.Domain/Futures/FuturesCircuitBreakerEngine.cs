using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Futures;

/// <summary>
/// The stage 39 objective's "Futures circuit breakers": evaluates a
/// <see cref="FuturesAccountSnapshot"/> against two account-wide danger signals — maintenance
/// margin ratio approaching liquidation, and unrealized loss eroding margin balance — and, when a
/// <see cref="SafetyStateMachine"/> is supplied, halts it. Mirrors
/// <c>CircuitBreakers.CircuitBreakerEngine</c>'s shape (a pure computation over caller-supplied
/// data, every check always runs, every outcome reported for explainability) but simplified to a
/// single severity tier: unlike spot's cooldown/lockout split, both futures checks here always
/// drive <see cref="SafetyState.Halted"/> — proximity to liquidation is not a condition this
/// platform treats as merely "cool down and retry automatically," it requires an explicit operator
/// recovery action, the same as spot's own drawdown/per-trade-loss breakers.
/// </summary>
public static class FuturesCircuitBreakerEngine
{
    public static FuturesCircuitBreakerEvaluation Evaluate(FuturesCircuitBreakerContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        List<FuturesCircuitBreakerOutcome> outcomes =
        [
            CheckMaintenanceMarginRatio(context),
            CheckUnrealizedLossRatio(context),
        ];

        bool haltRequired = outcomes.Any(o => o.Triggered);

        if (haltRequired && context.SafetyMachine is { } safetyMachine && safetyMachine.CanTransitionTo(SafetyState.Halted))
        {
            FuturesCircuitBreakerOutcome firstFired = outcomes.First(o => o.Triggered);
            SafetyTrigger trigger = firstFired.Kind == FuturesCircuitBreakerKind.MaintenanceMarginRatio
                ? SafetyTrigger.FuturesMaintenanceMarginBreach
                : SafetyTrigger.FuturesUnrealizedLossLimitExceeded;
            safetyMachine.Halt(trigger, context.EvaluatedAtUtc);
        }

        return new FuturesCircuitBreakerEvaluation(outcomes, haltRequired);
    }

    private static FuturesCircuitBreakerOutcome CheckMaintenanceMarginRatio(FuturesCircuitBreakerContext context)
    {
        const FuturesCircuitBreakerKind kind = FuturesCircuitBreakerKind.MaintenanceMarginRatio;

        if (context.Parameters.MaxMaintenanceMarginRatio is not { } limit)
        {
            return FuturesCircuitBreakerOutcome.NotTriggered(kind, "Maintenance margin ratio limit is not configured.");
        }

        decimal ratio = context.Account.TotalMarginBalance > 0m
            ? context.Account.TotalMaintMargin / context.Account.TotalMarginBalance
            : 1m;

        if (ratio >= limit.Value)
        {
            return FuturesCircuitBreakerOutcome.Fired(
                kind, $"Maintenance margin ratio {ratio:P2} is at or above the limit of {limit.Value:P2}.");
        }

        return FuturesCircuitBreakerOutcome.NotTriggered(kind, $"Maintenance margin ratio ({ratio:P2}) is within tolerance.");
    }

    private static FuturesCircuitBreakerOutcome CheckUnrealizedLossRatio(FuturesCircuitBreakerContext context)
    {
        const FuturesCircuitBreakerKind kind = FuturesCircuitBreakerKind.UnrealizedLossRatio;

        if (context.Parameters.MaxUnrealizedLossRatio is not { } limit)
        {
            return FuturesCircuitBreakerOutcome.NotTriggered(kind, "Unrealized loss ratio limit is not configured.");
        }

        if (context.Account.TotalUnrealizedProfit >= 0m)
        {
            return FuturesCircuitBreakerOutcome.NotTriggered(kind, "No net unrealized loss.");
        }

        decimal lossRatio = context.Account.TotalMarginBalance > 0m
            ? Math.Abs(context.Account.TotalUnrealizedProfit) / context.Account.TotalMarginBalance
            : 1m;

        if (lossRatio >= limit.Value)
        {
            return FuturesCircuitBreakerOutcome.Fired(
                kind, $"Unrealized loss ratio {lossRatio:P2} is at or above the limit of {limit.Value:P2}.");
        }

        return FuturesCircuitBreakerOutcome.NotTriggered(kind, $"Unrealized loss ratio ({lossRatio:P2}) is within tolerance.");
    }
}
