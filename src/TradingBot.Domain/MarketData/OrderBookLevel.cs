using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.MarketData;

/// <summary>One price level in an order book snapshot or diff. In a diff, a zero
/// <see cref="Quantity"/> means "remove this price level entirely" (Binance's documented depth
/// update semantics) — a snapshot never contains a zero-quantity level.</summary>
public readonly record struct OrderBookLevel
{
    private OrderBookLevel(decimal price, decimal quantity)
    {
        Price = price;
        Quantity = quantity;
    }

    public decimal Price { get; }

    /// <summary>Zero means "remove this level" when this appears in a diff.</summary>
    public decimal Quantity { get; }

    public static OrderBookLevel Create(decimal price, decimal quantity)
    {
        Guard.AgainstNegativeOrZero(price, nameof(price));
        Guard.AgainstNegative(quantity, nameof(quantity));

        return new OrderBookLevel(price, quantity);
    }
}
