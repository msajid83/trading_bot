using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>Binance's <c>LOT_SIZE</c> filter: the valid range and increment for an order's
/// quantity on this symbol.</summary>
public sealed record LotSizeFilter
{
    private LotSizeFilter(decimal minQty, decimal maxQty, decimal stepSize)
    {
        MinQty = minQty;
        MaxQty = maxQty;
        StepSize = stepSize;
    }

    public decimal MinQty { get; }

    /// <summary>Zero means unbounded.</summary>
    public decimal MaxQty { get; }

    /// <summary>Zero means no increment restriction.</summary>
    public decimal StepSize { get; }

    public static LotSizeFilter Create(decimal minQty, decimal maxQty, decimal stepSize)
    {
        Guard.AgainstNegative(minQty, nameof(minQty));
        Guard.AgainstNegative(maxQty, nameof(maxQty));
        Guard.AgainstNegative(stepSize, nameof(stepSize));

        if (maxQty != 0m && maxQty < minQty)
        {
            throw new ArgumentException(
                $"maxQty ({maxQty}) must not be less than minQty ({minQty}) unless it is 0 (unbounded).",
                nameof(maxQty));
        }

        return new LotSizeFilter(minQty, maxQty, stepSize);
    }

    public bool IsQuantityValid(decimal quantity)
    {
        if (quantity < MinQty)
        {
            return false;
        }

        if (MaxQty != 0m && quantity > MaxQty)
        {
            return false;
        }

        return StepSize == 0m || (quantity - MinQty) % StepSize == 0m;
    }
}
