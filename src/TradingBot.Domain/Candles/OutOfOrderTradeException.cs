using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Candles;

/// <summary>
/// Thrown by <see cref="CandleSeries.ApplyTrade"/> when a trade's timestamp precedes the last
/// trade already applied to this series — a genuine ordering violation on otherwise valid data
/// (a duplicate delivery, a reordered message, a clock anomaly upstream). The series is left
/// unmodified; the caller (<c>Application.MarketData.CandleEngine</c>) decides whether this
/// counts toward symbol quarantine, consistent with "missing, stale, conflicting or delayed data
/// must fail closed" — a candle built from data known to be out of order must never be trusted
/// silently.
/// </summary>
public sealed class OutOfOrderTradeException : DomainException
{
    public OutOfOrderTradeException(Symbol symbol, Instant lastTradeTimeUtc, Instant attemptedTradeTimeUtc)
        : base($"Out-of-order trade for {symbol}: last applied trade time {lastTradeTimeUtc}, " +
               $"attempted trade time {attemptedTradeTimeUtc} is earlier.")
    {
        Symbol = symbol;
        LastTradeTimeUtc = lastTradeTimeUtc;
        AttemptedTradeTimeUtc = attemptedTradeTimeUtc;
    }

    public Symbol Symbol { get; }

    public Instant LastTradeTimeUtc { get; }

    public Instant AttemptedTradeTimeUtc { get; }
}
