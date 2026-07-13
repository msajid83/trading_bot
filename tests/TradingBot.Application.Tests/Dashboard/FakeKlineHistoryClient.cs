using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Dashboard;

internal sealed class FakeKlineHistoryClient : IKlineHistoryClient
{
    public Dictionary<string, IReadOnlyList<Candle>> CandlesBySymbol { get; } = [];

    /// <summary>Symbols in this set throw <see cref="ExchangeRequestException"/> instead of returning candles.</summary>
    public HashSet<string> FailingSymbols { get; } = [];

    public Task<IReadOnlyList<Candle>> GetHistoricalCandlesAsync(
        Symbol symbol, KlineInterval interval, int limit, CancellationToken cancellationToken)
    {
        if (FailingSymbols.Contains(symbol.Value))
        {
            throw new ExchangeRequestException($"Simulated failure for {symbol.Value}.");
        }

        return Task.FromResult(CandlesBySymbol.TryGetValue(symbol.Value, out IReadOnlyList<Candle>? candles) ? candles : []);
    }
}
