using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>
/// Base type for every parsed public market-data event. Consumers pattern-match on the concrete
/// derived type (<c>switch</c> on <see langword="is"/>/type patterns) rather than reading a
/// discriminator field — the sealed derived records below are the discriminator, checked by the
/// compiler.
/// </summary>
public abstract record MarketDataEvent
{
    private protected MarketDataEvent(Symbol symbol, Instant eventTimeUtc)
    {
        Symbol = symbol;
        EventTimeUtc = eventTimeUtc;
    }

    public Symbol Symbol { get; }

    public Instant EventTimeUtc { get; }
}
