using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>One <c>X-MBX-*</c> response header observed on a Binance REST response, e.g.
/// <c>X-MBX-USED-WEIGHT-1M: 42</c>. Captured generically by header name rather than a fixed set
/// of known headers — Binance varies which headers appear by endpoint and can add new ones.</summary>
public sealed record RateLimitHeaderReading
{
    private RateLimitHeaderReading(string headerName, int value)
    {
        HeaderName = headerName;
        Value = value;
    }

    public string HeaderName { get; }

    public int Value { get; }

    public static RateLimitHeaderReading Create(string headerName, int value)
    {
        Guard.AgainstNullOrWhiteSpace(headerName, nameof(headerName));

        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Value must not be negative.");
        }

        return new RateLimitHeaderReading(headerName, value);
    }
}
