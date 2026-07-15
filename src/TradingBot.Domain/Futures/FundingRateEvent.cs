using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>One historical funding settlement from Binance's <c>/fapi/v1/fundingRate</c>
/// endpoint. <see cref="FundingRate"/> is deliberately unconstrained in sign — a negative rate
/// (shorts pay longs) is a normal, frequent market condition, not an invalid value.</summary>
public sealed record FundingRateEvent
{
    private FundingRateEvent(Symbol symbol, decimal fundingRate, Instant fundingTimeUtc)
    {
        Symbol = symbol;
        FundingRate = fundingRate;
        FundingTimeUtc = fundingTimeUtc;
    }

    public Symbol Symbol { get; }

    public decimal FundingRate { get; }

    public Instant FundingTimeUtc { get; }

    public static FundingRateEvent Create(Symbol symbol, decimal fundingRate, Instant fundingTimeUtc) =>
        new(symbol, fundingRate, fundingTimeUtc);
}
