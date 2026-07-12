namespace TradingBot.Application.Exchange;

/// <summary>
/// Thrown when a request to the exchange fails after exhausting resilient-retry attempts —
/// a transport fault (network failure, timeout, persistent server error), not a business-rule
/// violation, so this does not extend <c>TradingBot.Domain.Primitives.DomainException</c>.
/// Callers (e.g. a readiness check) should treat this the same as "missing or stale data": fail
/// closed rather than proceed on an assumption.
/// </summary>
public class ExchangeRequestException : Exception
{
    public ExchangeRequestException(string message)
        : base(message)
    {
    }

    public ExchangeRequestException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
