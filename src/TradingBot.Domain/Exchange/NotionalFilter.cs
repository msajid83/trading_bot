using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// Binance's minimum (and, on the current <c>NOTIONAL</c> filter, maximum) order notional value
/// (price × quantity) for this symbol. Covers both the legacy <c>MIN_NOTIONAL</c> filter and its
/// replacement <c>NOTIONAL</c> filter, which the mapping layer normalizes into this one shape.
/// </summary>
public sealed record NotionalFilter
{
    private NotionalFilter(decimal minNotional, decimal maxNotional, bool applyMinToMarket, bool applyMaxToMarket)
    {
        MinNotional = minNotional;
        MaxNotional = maxNotional;
        ApplyMinToMarket = applyMinToMarket;
        ApplyMaxToMarket = applyMaxToMarket;
    }

    public decimal MinNotional { get; }

    /// <summary>Zero means unbounded (the legacy <c>MIN_NOTIONAL</c> filter has no maximum).</summary>
    public decimal MaxNotional { get; }

    public bool ApplyMinToMarket { get; }

    public bool ApplyMaxToMarket { get; }

    public static NotionalFilter Create(decimal minNotional, decimal maxNotional, bool applyMinToMarket, bool applyMaxToMarket)
    {
        Guard.AgainstNegative(minNotional, nameof(minNotional));
        Guard.AgainstNegative(maxNotional, nameof(maxNotional));

        if (maxNotional != 0m && maxNotional < minNotional)
        {
            throw new ArgumentException(
                $"maxNotional ({maxNotional}) must not be less than minNotional ({minNotional}) unless it is 0 (unbounded).",
                nameof(maxNotional));
        }

        return new NotionalFilter(minNotional, maxNotional, applyMinToMarket, applyMaxToMarket);
    }

    public bool IsNotionalValid(decimal notional)
    {
        if (notional < MinNotional)
        {
            return false;
        }

        return MaxNotional == 0m || notional <= MaxNotional;
    }
}
