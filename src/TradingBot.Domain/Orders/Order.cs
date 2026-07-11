using System.Threading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Orders;

/// <summary>
/// An order submitted (or about to be submitted) to the exchange. Every order carries a
/// <see cref="ClientOrderId"/> idempotency key and traces back to the approved
/// <see cref="TradeIntent"/> that authorized it, satisfying the non-negotiable rules that
/// order submission be idempotent/reconcilable and that only the risk engine — never a
/// strategy — puts an order in flight.
/// </summary>
public sealed class Order : StateMachineEntity<OrderState>
{
    private static readonly IReadOnlyDictionary<OrderState, IReadOnlySet<OrderState>> Transitions =
        new Dictionary<OrderState, IReadOnlySet<OrderState>>
        {
            [OrderState.PendingSubmission] = new HashSet<OrderState>
            {
                OrderState.Submitted,
                OrderState.Failed,
            },
            [OrderState.Submitted] = new HashSet<OrderState>
            {
                OrderState.Accepted,
                OrderState.Rejected,
                OrderState.Failed,
            },
            [OrderState.Accepted] = new HashSet<OrderState>
            {
                OrderState.PartiallyFilled,
                OrderState.Filled,
                OrderState.CancelRequested,
                OrderState.Expired,
            },
            [OrderState.PartiallyFilled] = new HashSet<OrderState>
            {
                OrderState.PartiallyFilled,
                OrderState.Filled,
                OrderState.CancelRequested,
                OrderState.Expired,
            },
            [OrderState.CancelRequested] = new HashSet<OrderState>
            {
                OrderState.Cancelled,
                OrderState.PartiallyFilled,
                OrderState.Filled,
            },
        };

    private readonly Lock _fillLock = new();
    private readonly List<Fill> _fills = [];

    private Order(
        OrderId id,
        ClientOrderId clientOrderId,
        TradeIntentId tradeIntentId,
        Symbol symbol,
        TradeSide side,
        OrderType type,
        TimeInForce timeInForce,
        Price? limitPrice,
        Quantity quantity,
        Instant createdAtUtc)
        : base(OrderState.PendingSubmission, Transitions)
    {
        Id = id;
        ClientOrderId = clientOrderId;
        TradeIntentId = tradeIntentId;
        Symbol = symbol;
        Side = side;
        Type = type;
        TimeInForce = timeInForce;
        LimitPrice = limitPrice;
        Quantity = quantity;
        CreatedAtUtc = createdAtUtc;
        FilledQuantity = 0m;
    }

    public OrderId Id { get; }

    /// <summary>The idempotency key sent to the exchange as <c>newClientOrderId</c>.</summary>
    public ClientOrderId ClientOrderId { get; }

    /// <summary>The approved TradeIntent that authorized this order — every order must trace
    /// back to one for explainability and audit.</summary>
    public TradeIntentId TradeIntentId { get; }

    public Symbol Symbol { get; }

    public TradeSide Side { get; }

    public OrderType Type { get; }

    public TimeInForce TimeInForce { get; }

    /// <summary>Required for <see cref="OrderType.Limit"/>, must be null for
    /// <see cref="OrderType.Market"/>.</summary>
    public Price? LimitPrice { get; }

    public Quantity Quantity { get; }

    public decimal FilledQuantity { get; private set; }

    /// <summary>Quantity-weighted average fill price; null until the first fill.</summary>
    public Price? AverageFillPrice { get; private set; }

    /// <summary>Exchange-assigned order id; null until the exchange accepts the order.</summary>
    public string? ExchangeOrderId { get; private set; }

    public Instant CreatedAtUtc { get; }

    public IReadOnlyList<Fill> Fills => _fills.AsReadOnly();

    public static Order Create(
        ClientOrderId clientOrderId,
        TradeIntentId tradeIntentId,
        Symbol symbol,
        TradeSide side,
        OrderType type,
        TimeInForce timeInForce,
        Quantity quantity,
        Instant createdAtUtc,
        Price? limitPrice = null)
    {
        if (type == OrderType.Limit && limitPrice is null)
        {
            throw new ArgumentException("A limit order requires a limit price.", nameof(limitPrice));
        }

        if (type == OrderType.Market && limitPrice is not null)
        {
            throw new ArgumentException("A market order must not specify a limit price.", nameof(limitPrice));
        }

        return new Order(
            OrderId.NewId(),
            clientOrderId,
            tradeIntentId,
            symbol,
            side,
            type,
            timeInForce,
            limitPrice,
            quantity,
            createdAtUtc);
    }

    public void MarkSubmitted(Instant occurredAtUtc) =>
        TransitionTo(OrderState.Submitted, occurredAtUtc, "Sent to exchange.");

    public void MarkSubmissionFailed(Instant occurredAtUtc, string reason) =>
        TransitionTo(OrderState.Failed, occurredAtUtc, reason);

    public void Accept(Instant occurredAtUtc, string exchangeOrderId)
    {
        Guard.AgainstNullOrWhiteSpace(exchangeOrderId, nameof(exchangeOrderId));
        TransitionTo(OrderState.Accepted, occurredAtUtc, "Accepted by exchange.");
        ExchangeOrderId = exchangeOrderId;
    }

    public void Reject(Instant occurredAtUtc, string reason) =>
        TransitionTo(OrderState.Rejected, occurredAtUtc, reason);

    /// <summary>
    /// Records an execution against this order, updating cumulative filled quantity and the
    /// quantity-weighted average fill price, then transitions to <see cref="OrderState.PartiallyFilled"/>
    /// or <see cref="OrderState.Filled"/> as appropriate. Throws <see cref="OrderOverfillException"/>
    /// if the fill would push cumulative filled quantity past the order's requested quantity —
    /// this must fail loudly rather than silently clamp.
    /// </summary>
    /// <remarks>
    /// The read-compute-write of <see cref="FilledQuantity"/>/<see cref="AverageFillPrice"/> is
    /// serialized under <see cref="_fillLock"/> as a single critical section spanning the base
    /// class's own <c>TransitionTo</c> call. Locking only inside <c>TransitionTo</c> (as the
    /// base class does for the state field alone) would not be sufficient here: two threads
    /// could each read the same "before" <see cref="FilledQuantity"/>, both pass the overfill
    /// check, and then each overwrite the other's fill bookkeeping — a lost update — even though
    /// the state transitions themselves were individually atomic. This is exactly the "no
    /// unsafe balance race" invariant from the Test Strategy.
    /// </remarks>
    public void RecordFill(Fill fill, Instant occurredAtUtc)
    {
        Guard.AgainstNull(fill, nameof(fill));

        if (fill.OrderId != Id)
        {
            throw new ArgumentException($"Fill {fill.Id} belongs to order {fill.OrderId}, not {Id}.", nameof(fill));
        }

        lock (_fillLock)
        {
            decimal previousFilled = FilledQuantity;
            decimal candidateFilled = previousFilled + fill.Quantity.Value;

            if (candidateFilled > Quantity.Value)
            {
                throw new OrderOverfillException(Id, Quantity.Value, candidateFilled);
            }

            OrderState nextState = candidateFilled == Quantity.Value ? OrderState.Filled : OrderState.PartiallyFilled;
            TransitionTo(nextState, occurredAtUtc, $"Fill {fill.Id} recorded.");

            decimal previousNotional = (AverageFillPrice?.Value ?? 0m) * previousFilled;
            decimal fillNotional = fill.Price.Value * fill.Quantity.Value;
            AverageFillPrice = Price.Create((previousNotional + fillNotional) / candidateFilled);
            FilledQuantity = candidateFilled;
            _fills.Add(fill);
        }
    }

    public void RequestCancel(Instant occurredAtUtc) =>
        TransitionTo(OrderState.CancelRequested, occurredAtUtc, "Cancel requested.");

    public void ConfirmCancelled(Instant occurredAtUtc) =>
        TransitionTo(OrderState.Cancelled, occurredAtUtc, "Cancel confirmed by exchange.");

    public void Expire(Instant occurredAtUtc, string reason) =>
        TransitionTo(OrderState.Expired, occurredAtUtc, reason);
}
