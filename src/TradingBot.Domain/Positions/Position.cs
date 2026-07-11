using System.Threading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Positions;

/// <summary>
/// A holding in one symbol. This stage models the position lifecycle and basic
/// quantity/realized-PnL bookkeeping; protective exits (stop-loss/take-profit orders attached
/// to a position) are implemented in stage 26.
/// </summary>
public sealed class Position : StateMachineEntity<PositionState>
{
    // Guards every multi-step read-compute-write below (quantity, average price, realized PnL)
    // as one critical section spanning the base class's own transition lock — the same
    // reasoning as TradingBot.Domain.Orders.Order._fillLock. Without this, concurrent
    // Increase/Reduce/Liquidate calls could each read the same "before" Quantity/PnL and
    // overwrite one another's update (a lost update / unsafe balance race).
    private readonly Lock _mutationLock = new();

    private static readonly IReadOnlyDictionary<PositionState, IReadOnlySet<PositionState>> Transitions =
        new Dictionary<PositionState, IReadOnlySet<PositionState>>
        {
            [PositionState.Opening] = new HashSet<PositionState>
            {
                PositionState.Open,
                PositionState.Liquidated,
            },
            [PositionState.Open] = new HashSet<PositionState>
            {
                PositionState.Reducing,
                PositionState.Closing,
                PositionState.Liquidated,
            },
            [PositionState.Reducing] = new HashSet<PositionState>
            {
                PositionState.Open,
                PositionState.Closing,
                PositionState.Closed,
                PositionState.Liquidated,
            },
            [PositionState.Closing] = new HashSet<PositionState>
            {
                PositionState.Closed,
                PositionState.Liquidated,
            },
        };

    private Position(
        PositionId id,
        Symbol symbol,
        PositionSide side,
        Quantity initialQuantity,
        Price entryPrice,
        Instant openedAtUtc)
        : base(PositionState.Opening, Transitions)
    {
        Id = id;
        Symbol = symbol;
        Side = side;
        Quantity = initialQuantity;
        AverageEntryPrice = entryPrice;
        RealizedPnl = 0m;
        OpenedAtUtc = openedAtUtc;
    }

    public PositionId Id { get; }

    public Symbol Symbol { get; }

    public PositionSide Side { get; }

    /// <summary>Current open size. Zero once <see cref="StateMachineEntity{TState}.State"/> is
    /// a terminal (closed/liquidated) state.</summary>
    public Quantity Quantity { get; private set; }

    public Price AverageEntryPrice { get; private set; }

    public decimal RealizedPnl { get; private set; }

    public Instant OpenedAtUtc { get; }

    public Instant? ClosedAtUtc { get; private set; }

    public static Position Open(
        Symbol symbol,
        PositionSide side,
        Quantity initialQuantity,
        Price entryPrice,
        Instant openedAtUtc)
    {
        var position = new Position(PositionId.NewId(), symbol, side, initialQuantity, entryPrice, openedAtUtc);
        position.TransitionTo(PositionState.Open, openedAtUtc, "First fill confirmed the position.");
        return position;
    }

    /// <summary>Adds to the position, updating the quantity-weighted average entry price.</summary>
    public void Increase(Quantity additionalQuantity, Price fillPrice, Instant occurredAtUtc)
    {
        lock (_mutationLock)
        {
            decimal previousNotional = AverageEntryPrice.Value * Quantity.Value;
            decimal additionalNotional = fillPrice.Value * additionalQuantity.Value;
            decimal newQuantity = Quantity.Value + additionalQuantity.Value;

            AverageEntryPrice = Price.Create((previousNotional + additionalNotional) / newQuantity);
            Quantity = Quantity.Create(newQuantity);

            if (State != PositionState.Open)
            {
                TransitionTo(PositionState.Open, occurredAtUtc, "Position increased.");
            }
        }
    }

    /// <summary>
    /// Reduces the position by <paramref name="reduceQuantity"/>, realizing PnL on the reduced
    /// portion. If this fully closes the position it transitions straight to
    /// <see cref="PositionState.Closed"/>; otherwise it transitions through
    /// <see cref="PositionState.Reducing"/> back to <see cref="PositionState.Open"/>.
    /// </summary>
    public void Reduce(Quantity reduceQuantity, Price exitPrice, Instant occurredAtUtc)
    {
        lock (_mutationLock)
        {
            if (reduceQuantity.Value > Quantity.Value)
            {
                throw new InvalidOperationException(
                    $"Cannot reduce position {Id} by {reduceQuantity.Value}; only {Quantity.Value} is open.");
            }

            decimal priceDelta = Side == PositionSide.Long
                ? exitPrice.Value - AverageEntryPrice.Value
                : AverageEntryPrice.Value - exitPrice.Value;
            RealizedPnl += priceDelta * reduceQuantity.Value;

            decimal remaining = Quantity.Value - reduceQuantity.Value;

            if (remaining == 0m)
            {
                TransitionTo(PositionState.Closing, occurredAtUtc, "Final reduction closes the position.");
                TransitionTo(PositionState.Closed, occurredAtUtc, "Position fully reduced.");
                ClosedAtUtc = occurredAtUtc;
                return;
            }

            TransitionTo(PositionState.Reducing, occurredAtUtc, "Position partially reduced.");
            Quantity = Quantity.Create(remaining);
            TransitionTo(PositionState.Open, occurredAtUtc, "Reduction complete; position remains open.");
        }
    }

    /// <summary>Force-closes the position outside the normal reduce flow (margin call, safety
    /// circuit breaker). Reachable from any non-terminal state.</summary>
    public void Liquidate(Price liquidationPrice, Instant occurredAtUtc, string reason)
    {
        lock (_mutationLock)
        {
            decimal priceDelta = Side == PositionSide.Long
                ? liquidationPrice.Value - AverageEntryPrice.Value
                : AverageEntryPrice.Value - liquidationPrice.Value;
            RealizedPnl += priceDelta * Quantity.Value;

            TransitionTo(PositionState.Liquidated, occurredAtUtc, reason);
            ClosedAtUtc = occurredAtUtc;
        }
    }
}
