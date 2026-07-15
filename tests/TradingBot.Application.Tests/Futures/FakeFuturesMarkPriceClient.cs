using TradingBot.Application.Futures;
using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Futures;

internal sealed class FakeFuturesMarkPriceClient : IFuturesMarkPriceClient
{
    public MarkPriceSample? SampleToReturn { get; set; }

    public Symbol? LastRequestedSymbol { get; private set; }

    public Task<MarkPriceSample> GetMarkPriceAsync(Symbol symbol, CancellationToken cancellationToken)
    {
        LastRequestedSymbol = symbol;
        return Task.FromResult(SampleToReturn ?? throw new InvalidOperationException("No mark price sample configured."));
    }
}
