using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reconciliation;

/// <summary>
/// Compares this platform's own tracked state against what the exchange reports and produces one
/// <see cref="ReconciliationMismatch"/> per discrepancy found — the "startup/continuous
/// reconciliation" and "mismatch handling" stage 27's objective names, built on the single
/// governing principle of "exchange authority": every recommended <see cref="ReconciliationAction"/>
/// updates local state to match the exchange, never the reverse. Mirrors
/// <c>Risk.PreTradeRiskEngine</c>'s shape (pure <c>TradingBot.Domain</c> computation over
/// caller-supplied data) and <c>CircuitBreakers.CircuitBreakerEngine</c>'s precedent of optionally
/// driving <see cref="Safety.SafetyStateMachine"/> directly when supplied.
/// </summary>
/// <remarks>
/// <b>Crash recovery</b>: when <see cref="ReconciliationContext.IsStartupReconciliation"/> and
/// <see cref="ReconciliationContext.PreviousShutdownWasUnclean"/> (computed by
/// <c>Bot.StartupMarker.DetermineIfPreviousShutdownWasUnclean</c> since stage 5, but never acted
/// on until this stage) are both true, *any* mismatch — even an otherwise auto-resolvable one —
/// escalates to <see cref="ReconciliationReport.SystemHaltRequired"/>. An unclean shutdown means
/// the last known local state cannot be fully trusted even where it superficially agrees with the
/// exchange, so a human confirming the reconciliation result before trading resumes is the "restart
/// cannot abandon unresolved exposure" principle in concrete form, not merely a best effort at
/// automatic correction.
/// </remarks>
public static class ReconciliationEngine
{
    private static readonly HashSet<OrderState> UnresolvedLocalStates =
    [
        OrderState.PendingSubmission, OrderState.Submitted, OrderState.Accepted, OrderState.PartiallyFilled, OrderState.CancelRequested,
    ];

    public static ReconciliationReport Evaluate(ReconciliationContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        List<ReconciliationMismatch> mismatches = [];

        mismatches.AddRange(FindMissingExchangeOrders(context));
        mismatches.AddRange(FindOrderStateAndQuantityMismatches(context));
        mismatches.AddRange(FindMissingLocalOrders(context));
        mismatches.AddRange(FindBalanceMismatches(context));

        bool anyNonAutoResolvable = mismatches.Any(m => !m.AutoResolvable);
        bool crashRecoveryEscalation = context.IsStartupReconciliation && context.PreviousShutdownWasUnclean && mismatches.Count > 0;
        bool systemHaltRequired = anyNonAutoResolvable || crashRecoveryEscalation;

        if (systemHaltRequired && context.SafetyMachine is { } machine && machine.CanTransitionTo(SafetyState.Halted))
        {
            machine.Halt(SafetyTrigger.UnresolvedReconciliationMismatch, context.EvaluatedAtUtc);
        }

        return new ReconciliationReport(mismatches, systemHaltRequired);
    }

    private static IEnumerable<ReconciliationMismatch> FindMissingExchangeOrders(ReconciliationContext context)
    {
        foreach (Order local in context.LocalOrders)
        {
            if (!UnresolvedLocalStates.Contains(local.State))
            {
                continue;
            }

            bool existsOnExchange = context.ExchangeOrders.Any(
                e => e.Symbol == local.Symbol && string.Equals(e.ClientOrderId, local.ClientOrderId.Value, StringComparison.Ordinal));

            if (!existsOnExchange)
            {
                yield return ReconciliationMismatch.ForOrder(
                    MismatchKind.MissingExchangeOrder, local.Symbol, ReconciliationAction.RequireManualReview, autoResolvable: false,
                    $"Local order {local.Id} is {local.State} but the exchange has no record of client order id '{local.ClientOrderId}'.",
                    clientOrderId: local.ClientOrderId.Value);
            }
        }
    }

    private static IEnumerable<ReconciliationMismatch> FindOrderStateAndQuantityMismatches(ReconciliationContext context)
    {
        foreach (Order local in context.LocalOrders)
        {
            OrderRecord? exchange = context.ExchangeOrders.FirstOrDefault(
                e => e.Symbol == local.Symbol && string.Equals(e.ClientOrderId, local.ClientOrderId.Value, StringComparison.Ordinal));

            if (exchange is null)
            {
                continue;
            }

            if (exchange.Status.IsTerminal && UnresolvedLocalStates.Contains(local.State))
            {
                yield return ReconciliationMismatch.ForOrder(
                    MismatchKind.OrderStateMismatch, local.Symbol, ReconciliationAction.UpdateLocalOrderStatus, autoResolvable: true,
                    $"Exchange reports order {exchange.ExchangeOrderId} as {exchange.Status}, but the local order is still {local.State}.",
                    clientOrderId: local.ClientOrderId.Value, exchangeOrderId: exchange.ExchangeOrderId);
            }
            else if (exchange.ExecutedQuantity != local.FilledQuantity)
            {
                yield return ReconciliationMismatch.ForOrder(
                    MismatchKind.OrderQuantityMismatch, local.Symbol, ReconciliationAction.UpdateLocalOrderStatus, autoResolvable: true,
                    $"Exchange reports order {exchange.ExchangeOrderId} executed quantity {exchange.ExecutedQuantity}, " +
                    $"but the local order has recorded {local.FilledQuantity} — a fill was likely missed.",
                    clientOrderId: local.ClientOrderId.Value, exchangeOrderId: exchange.ExchangeOrderId);
            }
        }
    }

    private static IEnumerable<ReconciliationMismatch> FindMissingLocalOrders(ReconciliationContext context)
    {
        foreach (OrderRecord exchange in context.ExchangeOrders)
        {
            if (exchange.ExecutedQuantity <= 0m)
            {
                continue;
            }

            bool existsLocally = context.LocalOrders.Any(
                l => l.Symbol == exchange.Symbol && string.Equals(l.ClientOrderId.Value, exchange.ClientOrderId, StringComparison.Ordinal));

            if (existsLocally)
            {
                continue;
            }

            Position? position = context.LocalPositions.FirstOrDefault(p => p.Symbol == exchange.Symbol);

            if (position is null)
            {
                yield return ReconciliationMismatch.ForOrder(
                    MismatchKind.MissingLocalOrder, exchange.Symbol, ReconciliationAction.RecordExternalTrade, autoResolvable: true,
                    $"Exchange order {exchange.ExchangeOrderId} (client id '{exchange.ClientOrderId}') has no matching local order " +
                    "and no tracked position exists for this symbol — recording as an external trade with no position impact.",
                    clientOrderId: exchange.ClientOrderId, exchangeOrderId: exchange.ExchangeOrderId, source: TradeSource.External);
                continue;
            }

            PositionCostBasisAdjustment? adjustment = null;
            bool autoResolvable = true;
            string explanation =
                $"Exchange order {exchange.ExchangeOrderId} (client id '{exchange.ClientOrderId}') has no matching local order — " +
                $"an external/manual trade affecting the tracked position for {exchange.Symbol}.";

            try
            {
                adjustment = CostBasisReconciler.ApplyExternalFill(
                    position.Side, position.Quantity, position.AverageEntryPrice, exchange.Side,
                    Quantity.Create(exchange.ExecutedQuantity), Price.Create(exchange.Price > 0m ? exchange.Price : position.AverageEntryPrice.Value));
            }
            catch (InvalidOperationException ex)
            {
                autoResolvable = false;
                explanation += $" {ex.Message}";
            }

            yield return ReconciliationMismatch.ForOrder(
                MismatchKind.MissingLocalOrder, exchange.Symbol,
                autoResolvable ? ReconciliationAction.AdjustPositionCostBasis : ReconciliationAction.RequireManualReview,
                autoResolvable, explanation,
                clientOrderId: exchange.ClientOrderId, exchangeOrderId: exchange.ExchangeOrderId, source: TradeSource.External,
                positionAdjustment: adjustment);
        }
    }

    private static IEnumerable<ReconciliationMismatch> FindBalanceMismatches(ReconciliationContext context)
    {
        if (context.ExpectedBalances is not { } expectedBalances || context.ExchangeBalances is not { } exchangeBalances)
        {
            yield break;
        }

        const decimal tolerance = 0.00000001m;

        foreach ((Asset asset, decimal expected) in expectedBalances)
        {
            decimal actual = exchangeBalances.FirstOrDefault(b => b.Asset == asset)?.Total ?? 0m;

            if (Math.Abs(actual - expected) > tolerance)
            {
                yield return ReconciliationMismatch.ForBalance(
                    asset, ReconciliationAction.RequireManualReview, autoResolvable: false,
                    $"Expected {asset} balance {expected} does not match exchange-reported {actual}.");
            }
        }
    }
}
