using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Account;

/// <summary>
/// One order as reported by Binance's account endpoints (<c>GET /api/v3/openOrders</c>,
/// <c>GET /api/v3/allOrders</c>) — a read-only historical/current fact from the exchange, distinct
/// from <c>Orders.Order</c>, this platform's own mutable order-lifecycle state machine (stage 25
/// reconciles the two). <see cref="ClientOrderId"/> is a plain string, not the
/// <c>ValueObjects.ClientOrderId</c> value object: an order could have been placed by another
/// tool against the same account and carry a client order id this platform never minted, which
/// must still be readable, not rejected by our own construction rules.
/// </summary>
public sealed record OrderRecord
{
    private OrderRecord(
        Symbol symbol, long exchangeOrderId, string clientOrderId, TradeSide side, ExchangeOrderType type,
        ExchangeOrderStatus status, decimal price, decimal originalQuantity, decimal executedQuantity,
        Instant createdAtUtc, Instant updatedAtUtc)
    {
        Symbol = symbol;
        ExchangeOrderId = exchangeOrderId;
        ClientOrderId = clientOrderId;
        Side = side;
        Type = type;
        Status = status;
        Price = price;
        OriginalQuantity = originalQuantity;
        ExecutedQuantity = executedQuantity;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Symbol Symbol { get; }

    public long ExchangeOrderId { get; }

    public string ClientOrderId { get; }

    public TradeSide Side { get; }

    public ExchangeOrderType Type { get; }

    public ExchangeOrderStatus Status { get; }

    public decimal Price { get; }

    public decimal OriginalQuantity { get; }

    public decimal ExecutedQuantity { get; }

    public Instant CreatedAtUtc { get; }

    public Instant UpdatedAtUtc { get; }

    public static OrderRecord Create(
        Symbol symbol, long exchangeOrderId, string clientOrderId, TradeSide side, ExchangeOrderType type,
        ExchangeOrderStatus status, decimal price, decimal originalQuantity, decimal executedQuantity,
        Instant createdAtUtc, Instant updatedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(clientOrderId, nameof(clientOrderId));
        Guard.AgainstNegative(price, nameof(price));
        Guard.AgainstNegative(originalQuantity, nameof(originalQuantity));
        Guard.AgainstNegative(executedQuantity, nameof(executedQuantity));

        if (executedQuantity > originalQuantity)
        {
            throw new ArgumentException(
                $"executedQuantity ({executedQuantity}) must not exceed originalQuantity ({originalQuantity}).",
                nameof(executedQuantity));
        }

        return new OrderRecord(
            symbol, exchangeOrderId, clientOrderId, side, type, status, price, originalQuantity, executedQuantity,
            createdAtUtc, updatedAtUtc);
    }
}
