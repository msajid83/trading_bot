namespace TradingBot.Application.Execution;

/// <summary>
/// Thrown when the exchange definitively rejected an order submission — a 4xx response the
/// executor did not retry (see <c>Infrastructure.Binance.ResilientHttpRequestExecutor</c>, which
/// only retries transport failures, 429/418 rate-limit signals, and 5xx) carrying Binance's own
/// error code and message. Distinct from <c>Exchange.ExchangeRequestException</c> (which means "we
/// don't know whether the exchange ever saw this request") precisely so
/// <c>OrderExecutionCoordinator</c> can tell a definite "no" apart from an ambiguous outcome that
/// needs unknown-state resolution before either <c>Orders.Order.Reject</c> or
/// <c>Orders.Order.MarkSubmissionFailed</c> can safely be called.
/// </summary>
public sealed class OrderRejectedException : Exception
{
    public OrderRejectedException(int errorCode, string errorMessage)
        : base($"Order rejected by exchange (code {errorCode}): {errorMessage}")
    {
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    public int ErrorCode { get; }

    public string ErrorMessage { get; }
}
