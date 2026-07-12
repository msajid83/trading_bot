using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.MarketData;

/// <summary>Port over Binance's public <c>GET /api/v3/klines</c> endpoint — already-closed
/// historical candles used to warm up a <c>Domain.Candles.CandleSeries</c> with context before
/// any live trade arrives.</summary>
public interface IKlineHistoryClient
{
    public Task<IReadOnlyList<Candle>> GetHistoricalCandlesAsync(
        Symbol symbol, KlineInterval interval, int limit, CancellationToken cancellationToken);
}
