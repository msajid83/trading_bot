using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Account;

/// <summary>Binance's <c>executionReport</c> user-data event: fires on every state change to one
/// of the account's orders (acceptance, a partial or full fill, cancellation, rejection,
/// expiry).</summary>
public sealed record OrderUpdateEvent : UserDataEvent
{
    private OrderUpdateEvent(
        Instant eventTimeUtc, Symbol symbol, string clientOrderId, TradeSide side, ExchangeOrderType type,
        ExchangeOrderStatus status, string executionType, decimal price, decimal originalQuantity,
        decimal lastExecutedQuantity, decimal cumulativeFilledQuantity, decimal lastExecutedPrice,
        long orderId, decimal commissionAmount, Asset? commissionAsset, Instant transactionTimeUtc)
        : base(eventTimeUtc)
    {
        Symbol = symbol;
        ClientOrderId = clientOrderId;
        Side = side;
        Type = type;
        Status = status;
        ExecutionType = executionType;
        Price = price;
        OriginalQuantity = originalQuantity;
        LastExecutedQuantity = lastExecutedQuantity;
        CumulativeFilledQuantity = cumulativeFilledQuantity;
        LastExecutedPrice = lastExecutedPrice;
        OrderId = orderId;
        CommissionAmount = commissionAmount;
        CommissionAsset = commissionAsset;
        TransactionTimeUtc = transactionTimeUtc;
    }

    public Symbol Symbol { get; }

    public string ClientOrderId { get; }

    public TradeSide Side { get; }

    public ExchangeOrderType Type { get; }

    public ExchangeOrderStatus Status { get; }

    /// <summary>Why this report was sent — e.g. "NEW", "TRADE", "CANCELED", "REJECTED",
    /// "EXPIRED". Open vocabulary, kept as a plain validated string rather than a dedicated type:
    /// it is a reason code, not a piece of exchange metadata other parts of the domain reason
    /// about structurally.</summary>
    public string ExecutionType { get; }

    public decimal Price { get; }

    public decimal OriginalQuantity { get; }

    public decimal LastExecutedQuantity { get; }

    public decimal CumulativeFilledQuantity { get; }

    public decimal LastExecutedPrice { get; }

    public long OrderId { get; }

    public decimal CommissionAmount { get; }

    /// <summary>Null when this report carries no fill (e.g. a plain acceptance or cancellation).</summary>
    public Asset? CommissionAsset { get; }

    public Instant TransactionTimeUtc { get; }

    public static OrderUpdateEvent Create(
        Instant eventTimeUtc, Symbol symbol, string clientOrderId, TradeSide side, ExchangeOrderType type,
        ExchangeOrderStatus status, string executionType, decimal price, decimal originalQuantity,
        decimal lastExecutedQuantity, decimal cumulativeFilledQuantity, decimal lastExecutedPrice,
        long orderId, decimal commissionAmount, Asset? commissionAsset, Instant transactionTimeUtc)
    {
        Guard.AgainstNullOrWhiteSpace(clientOrderId, nameof(clientOrderId));
        Guard.AgainstNullOrWhiteSpace(executionType, nameof(executionType));
        Guard.AgainstNegative(price, nameof(price));
        Guard.AgainstNegative(originalQuantity, nameof(originalQuantity));
        Guard.AgainstNegative(lastExecutedQuantity, nameof(lastExecutedQuantity));
        Guard.AgainstNegative(cumulativeFilledQuantity, nameof(cumulativeFilledQuantity));
        Guard.AgainstNegative(lastExecutedPrice, nameof(lastExecutedPrice));
        Guard.AgainstNegative(commissionAmount, nameof(commissionAmount));

        return new OrderUpdateEvent(
            eventTimeUtc, symbol, clientOrderId, side, type, status, executionType, price, originalQuantity,
            lastExecutedQuantity, cumulativeFilledQuantity, lastExecutedPrice, orderId, commissionAmount,
            commissionAsset, transactionTimeUtc);
    }
}
