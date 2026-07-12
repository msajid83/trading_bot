using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// Evaluates realized trading performance against the eight named limit categories stage 24's
/// objective lists, and — when a <see cref="Safety.SafetyStateMachine"/> is supplied — drives it.
/// Mirrors <c>Risk.PreTradeRiskEngine</c>'s shape: a pure <c>TradingBot.Domain</c> computation over
/// caller-supplied data (no equity-curve tracking, no persistence of its own), every check always
/// runs, and every outcome — fired or not — is reported for explainability.
/// </summary>
/// <remarks>
/// <see cref="CircuitBreakerKind.RollingLoss"/> and <see cref="CircuitBreakerKind.ConsecutiveLoss"/>
/// are <see cref="CircuitBreakerAction.Cooldown"/>-tier: a fired breach produces a new
/// <see cref="ActiveCooldown"/> the caller must persist and feed back via
/// <see cref="CircuitBreakerContext.ActiveCooldowns"/>, and (if a safety machine is supplied)
/// moves it to <see cref="SafetyState.Degraded"/>. Every other kind is
/// <see cref="CircuitBreakerAction.Lockout"/>-tier: <see cref="CircuitBreakerKind.PerTradeLoss"/>,
/// <see cref="CircuitBreakerKind.DailyLoss"/>, <see cref="CircuitBreakerKind.WeeklyLoss"/>, and
/// <see cref="CircuitBreakerKind.Drawdown"/> move the safety machine to
/// <see cref="SafetyState.Halted"/> (requiring an explicit operator action to recover, per that
/// machine's own design); <see cref="CircuitBreakerKind.StrategyLoss"/>/
/// <see cref="CircuitBreakerKind.SymbolLoss"/> are scoped to one strategy/symbol and are reported
/// via <see cref="CircuitBreakerEvaluation.HaltedStrategies"/>/<see cref="CircuitBreakerEvaluation.HaltedSymbols"/>
/// rather than touching the (inherently system-wide) safety machine at all — enforcing that scoped
/// halt is a future stage's responsibility (e.g. <c>Strategies.StrategyInstance.Pause</c>), not
/// invented here.
/// </remarks>
public static class CircuitBreakerEngine
{
    private static readonly SafetyTrigger[] LockoutPriority =
    [
        SafetyTrigger.SevereDrawdown,
        SafetyTrigger.PerTradeLossLimitExceeded,
        SafetyTrigger.DailyLossLimitExceeded,
        SafetyTrigger.WeeklyLossLimitExceeded,
    ];

    private static readonly SafetyTrigger[] CooldownPriority =
    [
        SafetyTrigger.ConsecutiveLossLimitExceeded,
        SafetyTrigger.RollingLossLimitExceeded,
    ];

    public static CircuitBreakerEvaluation Evaluate(CircuitBreakerContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        var haltedStrategies = new SortedSet<string>(StringComparer.Ordinal);
        var haltedSymbols = new SortedSet<string>(StringComparer.Ordinal);

        foreach (ActiveCooldown cooldown in (context.ActiveCooldowns ?? []).Where(c => c.IsActive(context.EvaluatedAtUtc)))
        {
            if (cooldown.Scope == CircuitBreakerScope.Strategy && cooldown.ScopeKey is { } strategyKey)
            {
                haltedStrategies.Add(strategyKey);
            }
            else if (cooldown.Scope == CircuitBreakerScope.Symbol && cooldown.ScopeKey is { } symbolKey)
            {
                haltedSymbols.Add(symbolKey);
            }
        }

        var outcomes = new List<CircuitBreakerOutcome>
        {
            CheckPerTradeLoss(context),
            CheckDailyLoss(context),
            CheckWeeklyLoss(context),
            CheckRollingLoss(context, out ActiveCooldown? rollingCooldown),
            CheckDrawdown(context),
            CheckConsecutiveLoss(context, out ActiveCooldown? consecutiveCooldown),
        };

        outcomes.AddRange(CheckStrategyLoss(context, haltedStrategies));
        outcomes.AddRange(CheckSymbolLoss(context, haltedSymbols));

        List<ActiveCooldown> newCooldowns = [.. new[] { rollingCooldown, consecutiveCooldown }.Where(c => c is not null).Select(c => c!)];

        List<SafetyTrigger> firedLockoutTriggers = outcomes
            .Where(o => o.Triggered && o.Action == CircuitBreakerAction.Lockout && o.Scope == CircuitBreakerScope.System)
            .Select(o => MapToTrigger(o.Kind))
            .ToList();

        List<SafetyTrigger> firedCooldownTriggers = outcomes
            .Where(o => o.Triggered && o.Action == CircuitBreakerAction.Cooldown && o.Scope == CircuitBreakerScope.System)
            .Select(o => MapToTrigger(o.Kind))
            .ToList();

        bool systemHaltRequired = firedLockoutTriggers.Count > 0;

        if (context.SafetyMachine is { } safetyMachine)
        {
            if (systemHaltRequired && safetyMachine.CanTransitionTo(SafetyState.Halted))
            {
                SafetyTrigger trigger = LockoutPriority.First(firedLockoutTriggers.Contains);
                safetyMachine.Halt(trigger, context.EvaluatedAtUtc);
            }
            else if (!systemHaltRequired && firedCooldownTriggers.Count > 0 && safetyMachine.CanTransitionTo(SafetyState.Degraded))
            {
                SafetyTrigger trigger = CooldownPriority.First(firedCooldownTriggers.Contains);
                safetyMachine.ReportDegraded(trigger, context.EvaluatedAtUtc);
            }
        }

        return new CircuitBreakerEvaluation(outcomes, newCooldowns, systemHaltRequired, [.. haltedStrategies], [.. haltedSymbols]);
    }

    private static SafetyTrigger MapToTrigger(CircuitBreakerKind kind) => kind switch
    {
        CircuitBreakerKind.PerTradeLoss => SafetyTrigger.PerTradeLossLimitExceeded,
        CircuitBreakerKind.DailyLoss => SafetyTrigger.DailyLossLimitExceeded,
        CircuitBreakerKind.WeeklyLoss => SafetyTrigger.WeeklyLossLimitExceeded,
        CircuitBreakerKind.RollingLoss => SafetyTrigger.RollingLossLimitExceeded,
        CircuitBreakerKind.Drawdown => SafetyTrigger.SevereDrawdown,
        CircuitBreakerKind.ConsecutiveLoss => SafetyTrigger.ConsecutiveLossLimitExceeded,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This kind has no system-wide SafetyTrigger mapping."),
    };

    private static CircuitBreakerOutcome CheckPerTradeLoss(CircuitBreakerContext context)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.PerTradeLoss;

        if (context.Parameters.MaxPerTradeLossPercent is not { } limit)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Per-trade loss limit is not configured.");
        }

        ClosedTradeOutcome? mostRecent = context.ClosedTrades.OrderByDescending(t => t.ClosedAtUtc.Value).FirstOrDefault();
        if (mostRecent is null)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "No closed trades to evaluate.");
        }

        if (mostRecent.RealizedPnl >= 0m)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Most recent trade was not a loss.");
        }

        decimal lossFraction = FractionOfEquity(mostRecent.RealizedPnl, context.CurrentEquity);
        if (lossFraction >= limit.Value)
        {
            return CircuitBreakerOutcome.Fired(
                kind, CircuitBreakerScope.System, null, CircuitBreakerAction.Lockout,
                $"Most recent trade lost {lossFraction:P2} of equity, at or above the per-trade limit of {limit.Value:P2}.");
        }

        return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, $"Most recent trade's loss ({lossFraction:P2}) is within tolerance.");
    }

    private static CircuitBreakerOutcome CheckDailyLoss(CircuitBreakerContext context)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.DailyLoss;

        decimal sum = context.ClosedTrades
            .Where(t => t.ClosedAtUtc.Value.Date == context.EvaluatedAtUtc.Value.Date)
            .Sum(t => t.RealizedPnl);

        return CheckAggregateLoss(kind, CircuitBreakerScope.System, null, sum, context.CurrentEquity, context.Policy.MaxDailyLossPercent, "today", CircuitBreakerAction.Lockout);
    }

    private static CircuitBreakerOutcome CheckWeeklyLoss(CircuitBreakerContext context)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.WeeklyLoss;

        if (context.Parameters.MaxWeeklyLossPercent is not { } limit)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Weekly loss limit is not configured.");
        }

        DateTimeOffset windowStart = context.EvaluatedAtUtc.Value - TimeSpan.FromDays(7);
        decimal sum = context.ClosedTrades.Where(t => t.ClosedAtUtc.Value >= windowStart).Sum(t => t.RealizedPnl);

        return CheckAggregateLoss(kind, CircuitBreakerScope.System, null, sum, context.CurrentEquity, limit, "over the trailing 7 days", CircuitBreakerAction.Lockout);
    }

    private static CircuitBreakerOutcome CheckRollingLoss(CircuitBreakerContext context, out ActiveCooldown? cooldown)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.RollingLoss;
        cooldown = null;

        if (context.Parameters.MaxRollingLossPercent is not { } limit)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Rolling loss limit is not configured.");
        }

        DateTimeOffset windowStart = context.EvaluatedAtUtc.Value - context.Parameters.RollingWindow;
        decimal sum = context.ClosedTrades.Where(t => t.ClosedAtUtc.Value >= windowStart).Sum(t => t.RealizedPnl);

        CircuitBreakerOutcome outcome = CheckAggregateLoss(
            kind, CircuitBreakerScope.System, null, sum, context.CurrentEquity, limit,
            $"over the trailing {context.Parameters.RollingWindow}", CircuitBreakerAction.Cooldown);

        if (outcome.Triggered)
        {
            Instant expiresAt = Instant.FromUtc(context.EvaluatedAtUtc.Value + context.Parameters.RollingLossCooldown);
            cooldown = new ActiveCooldown(kind, CircuitBreakerScope.System, null, context.EvaluatedAtUtc, expiresAt, outcome.Explanation);
        }

        return outcome;
    }

    private static CircuitBreakerOutcome CheckDrawdown(CircuitBreakerContext context)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.Drawdown;

        if (context.Parameters.MaxDrawdownPercent is not { } limit)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Drawdown limit is not configured.");
        }

        if (context.PeakEquity <= 0m)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "No positive peak equity recorded yet.");
        }

        decimal drawdownFraction = Math.Max(0m, (context.PeakEquity - context.CurrentEquity) / context.PeakEquity);
        if (drawdownFraction >= limit.Value)
        {
            return CircuitBreakerOutcome.Fired(
                kind, CircuitBreakerScope.System, null, CircuitBreakerAction.Lockout,
                $"Drawdown from peak equity is {drawdownFraction:P2}, at or above the limit of {limit.Value:P2}.");
        }

        return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, $"Drawdown ({drawdownFraction:P2}) is within tolerance.");
    }

    private static CircuitBreakerOutcome CheckConsecutiveLoss(CircuitBreakerContext context, out ActiveCooldown? cooldown)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.ConsecutiveLoss;
        cooldown = null;

        if (context.Parameters.MaxConsecutiveLosses is not { } limit)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, "Consecutive-loss limit is not configured.");
        }

        int consecutiveLosses = 0;
        foreach (ClosedTradeOutcome trade in context.ClosedTrades.OrderByDescending(t => t.ClosedAtUtc.Value))
        {
            if (trade.RealizedPnl >= 0m)
            {
                break;
            }

            consecutiveLosses++;
        }

        if (consecutiveLosses >= limit)
        {
            string explanation = $"{consecutiveLosses} consecutive losing trades, at or above the limit of {limit}.";
            Instant expiresAt = Instant.FromUtc(context.EvaluatedAtUtc.Value + context.Parameters.ConsecutiveLossCooldown);
            cooldown = new ActiveCooldown(kind, CircuitBreakerScope.System, null, context.EvaluatedAtUtc, expiresAt, explanation);
            return CircuitBreakerOutcome.Fired(kind, CircuitBreakerScope.System, null, CircuitBreakerAction.Cooldown, explanation);
        }

        return CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.System, null, $"{consecutiveLosses} consecutive losing trades is within tolerance.");
    }

    private static List<CircuitBreakerOutcome> CheckStrategyLoss(CircuitBreakerContext context, SortedSet<string> haltedStrategies)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.StrategyLoss;

        if (context.Parameters.MaxStrategyLossPercent is not { } limit)
        {
            return [CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.Strategy, null, "Strategy loss limit is not configured.")];
        }

        var outcomes = new List<CircuitBreakerOutcome>();
        foreach (IGrouping<string, ClosedTradeOutcome> group in context.ClosedTrades.GroupBy(t => t.StrategyName))
        {
            CircuitBreakerOutcome outcome = CheckAggregateLoss(
                kind, CircuitBreakerScope.Strategy, group.Key, group.Sum(t => t.RealizedPnl), context.CurrentEquity, limit,
                $"attributable to strategy '{group.Key}'", CircuitBreakerAction.Lockout);

            if (outcome.Triggered)
            {
                haltedStrategies.Add(group.Key);
            }

            outcomes.Add(outcome);
        }

        if (outcomes.Count == 0)
        {
            outcomes.Add(CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.Strategy, null, "No closed trades to evaluate."));
        }

        return outcomes;
    }

    private static List<CircuitBreakerOutcome> CheckSymbolLoss(CircuitBreakerContext context, SortedSet<string> haltedSymbols)
    {
        const CircuitBreakerKind kind = CircuitBreakerKind.SymbolLoss;

        if (context.Parameters.MaxSymbolLossPercent is not { } limit)
        {
            return [CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.Symbol, null, "Symbol loss limit is not configured.")];
        }

        var outcomes = new List<CircuitBreakerOutcome>();
        foreach (IGrouping<string, ClosedTradeOutcome> group in context.ClosedTrades.GroupBy(t => t.Symbol.Value))
        {
            CircuitBreakerOutcome outcome = CheckAggregateLoss(
                kind, CircuitBreakerScope.Symbol, group.Key, group.Sum(t => t.RealizedPnl), context.CurrentEquity, limit,
                $"attributable to symbol {group.Key}", CircuitBreakerAction.Lockout);

            if (outcome.Triggered)
            {
                haltedSymbols.Add(group.Key);
            }

            outcomes.Add(outcome);
        }

        if (outcomes.Count == 0)
        {
            outcomes.Add(CircuitBreakerOutcome.NotTriggered(kind, CircuitBreakerScope.Symbol, null, "No closed trades to evaluate."));
        }

        return outcomes;
    }

    private static CircuitBreakerOutcome CheckAggregateLoss(
        CircuitBreakerKind kind,
        CircuitBreakerScope scope,
        string? scopeKey,
        decimal realizedSum,
        decimal currentEquity,
        Percentage limit,
        string windowDescription,
        CircuitBreakerAction action)
    {
        if (realizedSum >= 0m)
        {
            return CircuitBreakerOutcome.NotTriggered(kind, scope, scopeKey, $"No net loss {windowDescription}.");
        }

        decimal lossFraction = FractionOfEquity(realizedSum, currentEquity);
        if (lossFraction >= limit.Value)
        {
            return CircuitBreakerOutcome.Fired(
                kind, scope, scopeKey, action,
                $"Net loss {windowDescription} is {lossFraction:P2} of equity, at or above the limit of {limit.Value:P2}.");
        }

        return CircuitBreakerOutcome.NotTriggered(kind, scope, scopeKey, $"Net loss {windowDescription} ({lossFraction:P2}) is within tolerance.");
    }

    private static decimal FractionOfEquity(decimal amount, decimal equity) => equity > 0m ? Math.Abs(amount) / equity : 1m;
}
