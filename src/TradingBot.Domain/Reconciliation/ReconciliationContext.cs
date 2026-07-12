using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reconciliation;

/// <summary>
/// Everything <see cref="ReconciliationEngine"/> needs for one reconciliation pass — the
/// reconciliation analogue of <c>Risk.PreTradeRiskContext</c>/<c>CircuitBreakers.CircuitBreakerContext</c>.
/// <see cref="LocalOrders"/>/<see cref="LocalPositions"/> are this platform's own tracked state;
/// <see cref="ExchangeOrders"/>/<see cref="ExchangeBalances"/> are what the exchange itself
/// reports — the authority every mismatch is resolved against. <see cref="IsStartupReconciliation"/>/
/// <see cref="PreviousShutdownWasUnclean"/> (the latter from <c>Bot.StartupMarker.DetermineIfPreviousShutdownWasUnclean</c>,
/// already computed since stage 5) drive the crash-recovery escalation stage 27's objective names —
/// see <see cref="ReconciliationEngine"/>'s own doc comment.
/// </summary>
public sealed record ReconciliationContext(
    IReadOnlyList<Order> LocalOrders,
    IReadOnlyList<OrderRecord> ExchangeOrders,
    IReadOnlyList<Position> LocalPositions,
    Instant EvaluatedAtUtc,
    bool IsStartupReconciliation,
    bool PreviousShutdownWasUnclean,
    IReadOnlyDictionary<Asset, decimal>? ExpectedBalances = null,
    IReadOnlyList<AccountBalance>? ExchangeBalances = null,
    SafetyStateMachine? SafetyMachine = null);
