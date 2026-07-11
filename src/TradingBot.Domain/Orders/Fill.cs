using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Orders;

/// <summary>
/// An immutable record of one execution against an <see cref="Order"/>. Fills are events, not
/// entities with a lifecycle of their own — once recorded, a fill never changes.
/// </summary>
public sealed record Fill
{
    private Fill(
        FillId id,
        OrderId orderId,
        Price price,
        Quantity quantity,
        decimal commission,
        Asset commissionAsset,
        bool isMaker,
        Instant occurredAtUtc)
    {
        Id = id;
        OrderId = orderId;
        Price = price;
        Quantity = quantity;
        Commission = commission;
        CommissionAsset = commissionAsset;
        IsMaker = isMaker;
        OccurredAtUtc = occurredAtUtc;
    }

    public FillId Id { get; }

    public OrderId OrderId { get; }

    public Price Price { get; }

    public Quantity Quantity { get; }

    /// <summary>Non-negative; exchanges do not rebate more than zero commission through a fill
    /// event.</summary>
    public decimal Commission { get; }

    public Asset CommissionAsset { get; }

    public bool IsMaker { get; }

    public Instant OccurredAtUtc { get; }

    public static Fill Create(
        OrderId orderId,
        Price price,
        Quantity quantity,
        decimal commission,
        Asset commissionAsset,
        bool isMaker,
        Instant occurredAtUtc)
    {
        Guard.AgainstNegative(commission, nameof(commission));

        return new Fill(
            FillId.NewId(),
            orderId,
            price,
            quantity,
            commission,
            commissionAsset,
            isMaker,
            occurredAtUtc);
    }
}
