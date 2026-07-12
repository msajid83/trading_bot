using TradingBot.Application.Exchange;
using TradingBot.Domain.Exchange;

namespace TradingBot.Infrastructure.Tests.Binance;

internal sealed class FakeExchangeTimeClient : IExchangeTimeClient
{
    public ExchangeTimeSample? SampleToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public Task<ExchangeTimeSample> GetServerTimeAsync(CancellationToken cancellationToken)
    {
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(SampleToReturn ?? throw new InvalidOperationException("No sample configured."));
    }
}
