using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Sizing;

/// <summary>
/// One already-open position's notional exposure, as the sizing engine needs to see it —
/// deliberately not <c>Positions.Position</c> itself, which carries lifecycle/fill bookkeeping
/// this stage doesn't need and lacks the quote-asset/correlation-group data this stage does need.
/// <see cref="NotionalValue"/> is assumed by the caller to already be expressed in the same
/// reference currency as <see cref="PositionSizingContext.EquityQuoteValue"/> — this stage does
/// not perform cross-asset price conversion, matching every prior Domain-layer stage's boundary
/// between "compute over supplied data" and "fetch/convert that data."
/// </summary>
public sealed record ExistingExposure
{
    private ExistingExposure(Symbol symbol, Asset quoteAsset, string? correlationGroup, decimal notionalValue)
    {
        Symbol = symbol;
        QuoteAsset = quoteAsset;
        CorrelationGroup = correlationGroup;
        NotionalValue = notionalValue;
    }

    public Symbol Symbol { get; }

    public Asset QuoteAsset { get; }

    public string? CorrelationGroup { get; }

    public decimal NotionalValue { get; }

    public static ExistingExposure Create(Symbol symbol, Asset quoteAsset, string? correlationGroup, decimal notionalValue)
    {
        Guard.AgainstNegative(notionalValue, nameof(notionalValue));
        return new ExistingExposure(symbol, quoteAsset, correlationGroup, notionalValue);
    }
}
