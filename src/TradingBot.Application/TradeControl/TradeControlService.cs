using TradingBot.Application.Exchange;
using TradingBot.Application.Execution;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.TradeControl;

/// <summary>
/// The single orchestrator for every trade-control action this stage names: routing a
/// risk-approved <see cref="TradeIntent"/> to immediate submission or an operator-approval queue
/// depending on <see cref="OperatingMode"/>, pause/resume, order cancellation, operator-initiated
/// controlled close, and a latched emergency stop. Every capability here delegates to logic that
/// already existed before this stage — <see cref="OrderExecutionCoordinator"/> (stage 25),
/// <see cref="BotStateMachine.Pause"/>/<see cref="BotStateMachine.Resume"/>/
/// <see cref="BotStateMachine.EmergencyStop"/> and <see cref="SafetyStateMachine.EmergencyStop"/>
/// (both stage 02) — this class adds only the routing and sequencing between them, never a
/// second copy of any of their rules.
/// </summary>
/// <remarks>
/// <b>Controlled close bypasses <c>Risk.PreTradeRiskEngine</c> deliberately</b>, the same way
/// <c>Backtesting.BacktestEngine</c> and <c>PaperTrading.PaperTradingEngine</c> already do for
/// their own reasons (see their own doc comments): most of that engine's twelve checks are
/// entry-oriented (correlation exposure, notional limits, spread) and would make no sense — or
/// would actively block — an operator's own request to reduce an existing position's risk. A
/// controlled close can only ever shrink an existing position, never open a new one or increase
/// size, so skipping entry-risk checks here cannot increase exposure.
/// </remarks>
public sealed class TradeControlService(
    OrderExecutionCoordinator executionCoordinator,
    TradeApprovalQueue approvalQueue,
    BotStateMachine botStateMachine,
    SafetyStateMachine safetyStateMachine)
{
    /// <summary>Routes a risk-approved intent per <paramref name="mode"/>: submitted immediately
    /// in <see cref="OperatingMode.LiveAutonomous"/>, or queued for operator approval in
    /// <see cref="OperatingMode.LiveManual"/>. Any other mode is rejected — this service only
    /// ever handles real order submission, never backtest/paper/shadow paths, which each have
    /// their own dedicated engine.</summary>
    public async Task<TradeControlOutcome> SubmitOrQueueAsync(
        TradeIntent intent, OperatingMode mode, OrderType type, TimeInForce timeInForce, Quantity quantity, Price? limitPrice,
        Instant now, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(intent, nameof(intent));

        if (intent.State != TradeIntentState.Approved)
        {
            throw new InvalidOperationException($"Cannot route intent {intent.Id}: state is {intent.State}, not Approved.");
        }

        switch (mode)
        {
            case OperatingMode.LiveAutonomous:
                Order order = await executionCoordinator
                    .SubmitAsync(intent, type, timeInForce, quantity, limitPrice, now, cancellationToken)
                    .ConfigureAwait(false);
                return TradeControlOutcome.Submitted(order);

            case OperatingMode.LiveManual:
                approvalQueue.Enqueue(new PendingApproval(intent, type, timeInForce, quantity, limitPrice, now));
                return TradeControlOutcome.PendingApproval(intent);

            default:
                throw new InvalidOperationException(
                    $"TradeControlService only routes real-order submissions for LiveManual/LiveAutonomous, not {mode}.");
        }
    }

    public IReadOnlyList<TradeIntent> GetPendingApprovals() => approvalQueue.GetPendingIntents();

    public async Task<Order> ApproveAndSubmitAsync(TradeIntentId id, Instant now, CancellationToken cancellationToken)
    {
        PendingApproval approval = approvalQueue.Dequeue(id);
        return await executionCoordinator
            .SubmitAsync(approval.Intent, approval.Type, approval.TimeInForce, approval.Quantity, approval.LimitPrice, now, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Discards a pending intent without submitting it — the intent moves from
    /// <see cref="TradeIntentState.Approved"/> to <see cref="TradeIntentState.Discarded"/>, the
    /// same terminal state used for any approved intent never acted on.</summary>
    public void RejectPending(TradeIntentId id, Instant now, string reason)
    {
        PendingApproval approval = approvalQueue.Dequeue(id);
        approval.Intent.Discard(now, reason);
    }

    public void Pause(Instant now, string reason) => botStateMachine.Pause(now, reason);

    public void Resume(Instant now) => botStateMachine.Resume(now);

    public async Task CancelOrderAsync(Order order, Instant now, CancellationToken cancellationToken) =>
        await executionCoordinator.CancelAsync(order, now, cancellationToken).ConfigureAwait(false);

    /// <summary>Submits a market order to close <paramref name="position"/> in full, bypassing
    /// pre-trade risk (see this type's own doc comment for why that is safe here).</summary>
    public async Task<Order> ControlledCloseAsync(Position position, Price currentPrice, Instant now, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(position, nameof(position));

        TradeSide closeSide = position.Side == PositionSide.Long ? TradeSide.Sell : TradeSide.Buy;
        TradeIntent closeIntent = TradeIntent.Create(
            "operator:controlled-close", position.Symbol, closeSide, position.Quantity,
            "Operator-initiated controlled close: strictly reduces existing exposure, no new capital committed.", now, currentPrice);
        closeIntent.SubmitForRiskEvaluation(now);
        closeIntent.Approve(now, "Controlled close bypasses entry-oriented pre-trade risk checks — see TradeControlService's own doc comment.");

        return await executionCoordinator
            .SubmitAsync(closeIntent, OrderType.Market, TimeInForce.GoodTilCanceled, position.Quantity, null, now, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Latches both <see cref="BotStateMachine"/> and <see cref="SafetyStateMachine"/> into their
    /// respective <c>EmergencyStopped</c> states (each machine's own transition table permits
    /// this from every other state and forbids leaving it except via a full restart/explicit
    /// recovery — see their own doc comments), then attempts to cancel every supplied open order
    /// and close every supplied open position. One failure never stops the rest from being
    /// attempted.
    /// </summary>
    public async Task<EmergencyStopResult> TriggerEmergencyStopAsync(
        IReadOnlyList<Order> openOrders, IReadOnlyList<(Position Position, Price CurrentPrice)> openPositions, Instant now, string reason,
        CancellationToken cancellationToken)
    {
        Guard.AgainstNull(openOrders, nameof(openOrders));
        Guard.AgainstNull(openPositions, nameof(openPositions));

        if (botStateMachine.CanTransitionTo(BotOperationalState.EmergencyStopped))
        {
            botStateMachine.EmergencyStop(now, reason);
        }

        if (safetyStateMachine.CanTransitionTo(SafetyState.EmergencyStopped))
        {
            safetyStateMachine.EmergencyStop(now, reason);
        }

        var cancelled = new List<Order>();
        var cancelFailures = new List<(Order, string)>();

        foreach (Order order in openOrders)
        {
            try
            {
                await CancelOrderAsync(order, now, cancellationToken).ConfigureAwait(false);
                cancelled.Add(order);
            }
            catch (Exception ex) when (ex is ExchangeRequestException or OrderRejectedException or DomainException)
            {
                cancelFailures.Add((order, ex.Message));
            }
        }

        var closed = new List<Order>();
        var closeFailures = new List<(Position, string)>();

        foreach ((Position position, Price currentPrice) in openPositions)
        {
            try
            {
                closed.Add(await ControlledCloseAsync(position, currentPrice, now, cancellationToken).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is ExchangeRequestException or OrderRejectedException or DomainException)
            {
                closeFailures.Add((position, ex.Message));
            }
        }

        return new EmergencyStopResult(cancelled, cancelFailures, closed, closeFailures);
    }
}
