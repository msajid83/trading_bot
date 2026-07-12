using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.MarketData;

/// <summary>Scripted stand-in for the real Binance kline REST client — either returns a fixed
/// history or throws <see cref="ExchangeRequestException"/> to exercise
/// <see cref="CandleEngine"/>'s non-fatal warm-up-failure path.</summary>
internal sealed class FakeKlineHistoryClient(IReadOnlyList<Candle> history, bool throwOnCall = false) : IKlineHistoryClient
{
    public int CallCount { get; private set; }

    public Task<IReadOnlyList<Candle>> GetHistoricalCandlesAsync(
        Symbol symbol, KlineInterval interval, int limit, CancellationToken cancellationToken)
    {
        CallCount++;

        if (throwOnCall)
        {
            throw new ExchangeRequestException("Simulated warm-up failure.");
        }

        IReadOnlyList<Candle> matching = [.. history.Where(c => c.Symbol == symbol && c.Interval == interval)];
        return Task.FromResult(matching);
    }
}
