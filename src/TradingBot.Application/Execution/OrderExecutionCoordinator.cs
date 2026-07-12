using System.Globalization;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Execution;

/// <summary>
/// Orchestrates one <see cref="TradeIntent"/> through the full order-execution lifecycle:
/// building the <see cref="Order"/> aggregate with a deterministic <see cref="ClientOrderId"/>,
/// submitting it, and resolving the outcome — accepted (with any immediate fills), definitely
/// rejected, or ambiguous. An ambiguous outcome (the request may or may not have reached the
/// exchange, e.g. a timeout after retries) is never guessed at: <see cref="SubmitAsync"/> queries
/// the exchange by the same deterministic client order id before deciding between
/// <see cref="Order.Accept"/> (the exchange had it after all) and
/// <see cref="Order.MarkSubmissionFailed"/> (it never arrived) — the "unknown-state resolution"
/// stage 25's objective names. <see cref="ApplyOrderUpdate"/> is the complementary reactive path:
/// applying a later <see cref="OrderUpdateEvent"/> (from the already-existing stage 10 user-data
/// stream) to keep an <see cref="Order"/>'s partial/full fills and terminal status current after
/// submission.
/// </summary>
public sealed class OrderExecutionCoordinator(IOrderGatewayClient gatewayClient)
{
    /// <summary>
    /// Submits <paramref name="quantity"/> of <paramref name="intent"/>'s symbol/side as a new
    /// order. <paramref name="intent"/> must already be <see cref="TradeIntentState.Approved"/> —
    /// per the master prompt's "the risk engine is final authority for every order", nothing may
    /// reach the exchange without that prior approval, and this method enforces it rather than
    /// trusting the caller.
    /// </summary>
    public async Task<Order> SubmitAsync(
        TradeIntent intent,
        OrderType type,
        TimeInForce timeInForce,
        Quantity quantity,
        Price? limitPrice,
        Instant nowUtc,
        CancellationToken cancellationToken)
    {
        Guard.AgainstNull(intent, nameof(intent));

        if (intent.State != TradeIntentState.Approved)
        {
            throw new InvalidOperationException(
                $"Cannot submit an order for intent {intent.Id}: state is {intent.State}, not Approved.");
        }

        ClientOrderId clientOrderId = ClientOrderId.FromTradeIntent(intent.Id);
        Order order = Order.Create(clientOrderId, intent.Id, intent.Symbol, intent.Side, type, timeInForce, quantity, nowUtc, limitPrice);
        order.MarkSubmitted(nowUtc);

        var request = new OrderPlacementRequest(intent.Symbol, intent.Side, type, timeInForce, clientOrderId, quantity, limitPrice);

        try
        {
            ExchangeOrderAck ack = await gatewayClient.PlaceOrderAsync(request, cancellationToken).ConfigureAwait(false);
            ApplyAck(order, ack, nowUtc);
        }
        catch (OrderRejectedException ex)
        {
            order.Reject(nowUtc, $"{ex.ErrorCode}: {ex.ErrorMessage}");
        }
        catch (ExchangeRequestException)
        {
            await ResolveUnknownStateAsync(order, nowUtc, cancellationToken).ConfigureAwait(false);
        }

        return order;
    }

    /// <summary>
    /// Requests cancellation of an order already <see cref="OrderState.Accepted"/> or
    /// <see cref="OrderState.PartiallyFilled"/>. Like <see cref="SubmitAsync"/>, an ambiguous
    /// outcome triggers the same unknown-state resolution rather than assuming the cancel
    /// succeeded or failed.
    /// </summary>
    public async Task CancelAsync(Order order, Instant nowUtc, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(order, nameof(order));

        order.RequestCancel(nowUtc);

        try
        {
            ExchangeOrderAck ack = await gatewayClient.CancelOrderAsync(order.Symbol, order.ClientOrderId, cancellationToken).ConfigureAwait(false);
            ApplyAck(order, ack, nowUtc);
        }
        catch (ExchangeRequestException)
        {
            await ResolveUnknownStateAsync(order, nowUtc, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies one <see cref="OrderUpdateEvent"/> (a Binance <c>executionReport</c> from the
    /// user-data stream) to <paramref name="order"/> — the reactive fill/status reconciliation
    /// path, distinct from <see cref="SubmitAsync"/>'s own immediate-response handling. Safe to
    /// call multiple times as events arrive; each call only advances state that is still legal to
    /// advance (an already-terminal order is left untouched).
    /// </summary>
    public static void ApplyOrderUpdate(Order order, OrderUpdateEvent update, Instant occurredAtUtc)
    {
        Guard.AgainstNull(order, nameof(order));
        Guard.AgainstNull(update, nameof(update));

        if (!string.Equals(update.ClientOrderId, order.ClientOrderId.Value, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Update client order id '{update.ClientOrderId}' does not match order {order.Id}'s '{order.ClientOrderId}'.", nameof(update));
        }

        if (order.State is OrderState.PendingSubmission or OrderState.Submitted)
        {
            order.Accept(occurredAtUtc, update.OrderId.ToString(CultureInfo.InvariantCulture));
        }

        if (string.Equals(update.ExecutionType, "TRADE", StringComparison.OrdinalIgnoreCase)
            && update.LastExecutedQuantity > 0m
            && update.CommissionAsset is { } commissionAsset)
        {
            Fill fill = Fill.Create(
                order.Id, Price.Create(update.LastExecutedPrice), Quantity.Create(update.LastExecutedQuantity),
                update.CommissionAmount, commissionAsset, isMaker: false, occurredAtUtc);
            order.RecordFill(fill, occurredAtUtc);
        }

        if (update.Status == ExchangeOrderStatus.Canceled)
        {
            if (order.State is OrderState.Accepted or OrderState.PartiallyFilled)
            {
                order.RequestCancel(occurredAtUtc);
            }

            if (order.State == OrderState.CancelRequested)
            {
                order.ConfirmCancelled(occurredAtUtc);
            }
        }
        else if (update.Status == ExchangeOrderStatus.Rejected && order.CanTransitionTo(OrderState.Rejected))
        {
            order.Reject(occurredAtUtc, "Rejected by exchange (user-data stream).");
        }
        else if (update.Status == ExchangeOrderStatus.Expired && order.CanTransitionTo(OrderState.Expired))
        {
            order.Expire(occurredAtUtc, "Expired (user-data stream).");
        }
    }

    private async Task ResolveUnknownStateAsync(Order order, Instant nowUtc, CancellationToken cancellationToken)
    {
        ExchangeOrderAck? ack;
        try
        {
            ack = await gatewayClient.TryGetOrderAsync(order.Symbol, order.ClientOrderId, cancellationToken).ConfigureAwait(false);
        }
        catch (ExchangeRequestException)
        {
            // Still cannot determine the truth. Leave the order exactly where it is (Submitted or
            // CancelRequested) rather than guessing — a later resolution attempt can retry.
            return;
        }

        if (ack is null)
        {
            if (order.State is OrderState.Submitted)
            {
                order.MarkSubmissionFailed(
                    nowUtc, "Exchange has no record of this order after an ambiguous submission failure; treated as never received.");
            }

            // A CancelRequested order the exchange has no record of is a genuine anomaly (it was
            // Accepted a moment ago) that this method deliberately does not paper over by
            // guessing a terminal state — it is left as-is for manual reconciliation.
            return;
        }

        ApplyAck(order, ack, nowUtc);
    }

    private static void ApplyAck(Order order, ExchangeOrderAck ack, Instant nowUtc)
    {
        if (order.State is OrderState.PendingSubmission or OrderState.Submitted)
        {
            order.Accept(nowUtc, ack.ExchangeOrderId);
        }

        foreach (ExchangeOrderFill fill in ack.Fills)
        {
            Fill domainFill = Fill.Create(order.Id, fill.Price, fill.Quantity, fill.Commission, fill.CommissionAsset, isMaker: false, nowUtc);
            order.RecordFill(domainFill, nowUtc);
        }

        if (ack.Status == ExchangeOrderStatus.Rejected && order.CanTransitionTo(OrderState.Rejected))
        {
            order.Reject(nowUtc, "Rejected by exchange.");
        }
        else if (ack.Status == ExchangeOrderStatus.Canceled && order.CanTransitionTo(OrderState.Cancelled))
        {
            order.ConfirmCancelled(nowUtc);
        }
        else if (ack.Status == ExchangeOrderStatus.Expired && order.CanTransitionTo(OrderState.Expired))
        {
            order.Expire(nowUtc, "Expired (time-in-force not fully filled).");
        }
    }
}
