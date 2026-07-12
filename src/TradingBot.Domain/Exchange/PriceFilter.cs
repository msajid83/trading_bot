using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// Binance's <c>PRICE_FILTER</c>: the valid range and increment for an order's price on this
/// symbol. <see cref="MaxPrice"/> of zero means "no upper bound" and <see cref="TickSize"/> of
/// zero means "no increment restriction" — both are real values the exchange reports, not
/// missing data, so they are preserved rather than normalized away.
/// </summary>
public sealed record PriceFilter
{
    private PriceFilter(decimal minPrice, decimal maxPrice, decimal tickSize)
    {
        MinPrice = minPrice;
        MaxPrice = maxPrice;
        TickSize = tickSize;
    }

    public decimal MinPrice { get; }

    /// <summary>Zero means unbounded.</summary>
    public decimal MaxPrice { get; }

    /// <summary>Zero means no increment restriction.</summary>
    public decimal TickSize { get; }

    public static PriceFilter Create(decimal minPrice, decimal maxPrice, decimal tickSize)
    {
        Guard.AgainstNegative(minPrice, nameof(minPrice));
        Guard.AgainstNegative(maxPrice, nameof(maxPrice));
        Guard.AgainstNegative(tickSize, nameof(tickSize));

        if (maxPrice != 0m && maxPrice < minPrice)
        {
            throw new ArgumentException(
                $"maxPrice ({maxPrice}) must not be less than minPrice ({minPrice}) unless it is 0 (unbounded).",
                nameof(maxPrice));
        }

        return new PriceFilter(minPrice, maxPrice, tickSize);
    }

    /// <summary>Whether <paramref name="price"/> falls within range and lands on a valid tick
    /// increment. Pure validation, not rounding — callers that need to round a price to the
    /// nearest valid tick do so at the order-construction stage, not here.</summary>
    public bool IsPriceValid(decimal price)
    {
        if (price < MinPrice)
        {
            return false;
        }

        if (MaxPrice != 0m && price > MaxPrice)
        {
            return false;
        }

        return TickSize == 0m || (price - MinPrice) % TickSize == 0m;
    }
}
