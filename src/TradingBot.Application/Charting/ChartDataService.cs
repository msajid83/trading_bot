using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Charting;

/// <summary>Real, on-demand OHLCV candle fetch for one symbol via the already-wired
/// <see cref="IKlineHistoryClient"/> — the same port <c>Dashboard.DashboardSnapshotService</c>'s
/// scanner panel already uses, reused here rather than duplicated.</summary>
public sealed class ChartDataService(IKlineHistoryClient klineHistoryClient)
{
    private const int DefaultCandleCount = 100;

    public async Task<ChartSnapshot> GetChartAsync(Symbol symbol, int candleCount, CancellationToken cancellationToken)
    {
        int count = candleCount > 0 ? candleCount : DefaultCandleCount;

        try
        {
            IReadOnlyList<Candle> candles = await klineHistoryClient
                .GetHistoricalCandlesAsync(symbol, KlineInterval.OneMinute, count, cancellationToken)
                .ConfigureAwait(false);

            return new ChartSnapshot(
                true, null, [.. candles.Select(c => new ChartCandle(c.OpenTimeUtc, c.Open, c.High, c.Low, c.Close, c.Volume))]);
        }
        catch (ExchangeRequestException ex)
        {
            return new ChartSnapshot(false, ex.Message, []);
        }
    }
}
