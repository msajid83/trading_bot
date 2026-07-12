using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Account;

/// <summary>One historical fill as reported by Binance's <c>GET /api/v3/myTrades</c> endpoint.</summary>
public sealed record TradeRecord
{
    private TradeRecord(
        Symbol symbol, long tradeId, long orderId, decimal price, decimal quantity,
        decimal commission, Asset commissionAsset, bool isBuyer, bool isMaker, Instant tradeTimeUtc)
    {
        Symbol = symbol;
        TradeId = tradeId;
        OrderId = orderId;
        Price = price;
        Quantity = quantity;
        Commission = commission;
        CommissionAsset = commissionAsset;
        IsBuyer = isBuyer;
        IsMaker = isMaker;
        TradeTimeUtc = tradeTimeUtc;
    }

    public Symbol Symbol { get; }

    public long TradeId { get; }

    public long OrderId { get; }

    public decimal Price { get; }

    public decimal Quantity { get; }

    public decimal Commission { get; }

    public Asset CommissionAsset { get; }

    public bool IsBuyer { get; }

    public bool IsMaker { get; }

    public Instant TradeTimeUtc { get; }

    public static TradeRecord Create(
        Symbol symbol, long tradeId, long orderId, decimal price, decimal quantity,
        decimal commission, Asset commissionAsset, bool isBuyer, bool isMaker, Instant tradeTimeUtc)
    {
        Guard.AgainstNegativeOrZero(price, nameof(price));
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));
        Guard.AgainstNegative(commission, nameof(commission));

        return new TradeRecord(symbol, tradeId, orderId, price, quantity, commission, commissionAsset, isBuyer, isMaker, tradeTimeUtc);
    }
}
