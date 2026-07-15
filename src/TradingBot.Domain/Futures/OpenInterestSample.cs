using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>One reading of Binance's <c>/fapi/v1/openInterest</c> endpoint: the total outstanding
/// contracts for a symbol across all market participants at the moment observed.</summary>
public sealed record OpenInterestSample
{
    private OpenInterestSample(Symbol symbol, decimal openInterestContracts, Instant observedAtUtc)
    {
        Symbol = symbol;
        OpenInterestContracts = openInterestContracts;
        ObservedAtUtc = observedAtUtc;
    }

    public Symbol Symbol { get; }

    public decimal OpenInterestContracts { get; }

    public Instant ObservedAtUtc { get; }

    public static OpenInterestSample Create(Symbol symbol, decimal openInterestContracts, Instant observedAtUtc)
    {
        Guard.AgainstNegative(openInterestContracts, nameof(openInterestContracts));

        return new OpenInterestSample(symbol, openInterestContracts, observedAtUtc);
    }
}
