using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.MarketData;

/// <summary>
/// Normalizes the raw aggregate-trade stream into <see cref="Candle"/>s across every configured
/// timeframe for one symbol, end to end: warm up each timeframe's history from REST, buffer live
/// trades through a drop-oldest bounded channel so a slow consumer can never stall the upstream
/// WebSocket read loop (backpressure), validate trade ordering, and quarantine the symbol —
/// stopping further candle updates for it — once too many consecutive data-quality failures
/// accumulate. Subscribes only to <see cref="MarketDataStreamKind.AggregateTrade"/>, never both
/// that and <see cref="MarketDataStreamKind.Trade"/> together, to avoid double-counting the same
/// fills into candle volume.
/// </summary>
public sealed partial class CandleEngine(
    IMarketDataStreamClient streamClient,
    IKlineHistoryClient historyClient,
    TimeProvider timeProvider,
    ILogger<CandleEngine> logger,
    CandleEngineOptions options)
{
    public async IAsyncEnumerable<CandleUpdate> RunAsync(
        Symbol symbol, IReadOnlyList<KlineInterval> intervals, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (intervals.Count == 0)
        {
            throw new ArgumentException("At least one interval is required.", nameof(intervals));
        }

        Dictionary<KlineInterval, CandleSeries> seriesByInterval = [];

        foreach (KlineInterval interval in intervals)
        {
            CandleSeries series = CandleSeries.Create(symbol, interval, options.MaxRetainedCandlesPerSeries);
            await WarmUpAsync(series, symbol, interval, cancellationToken).ConfigureAwait(false);
            seriesByInterval[interval] = series;
        }

        SymbolQuarantineState quarantine = SymbolQuarantineState.Create(symbol, options.MaxConsecutiveFailuresBeforeQuarantine);
        StreamSubscription subscription = StreamSubscription.Create(symbol, MarketDataStreamKind.AggregateTrade);

        Channel<MarketDataEvent> buffer = Channel.CreateBounded<MarketDataEvent>(
            new BoundedChannelOptions(options.BackpressureBufferCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true,
            },
            _ => LogBackpressureDrop(logger, symbol.Value));

        IAsyncEnumerable<MarketDataEvent> upstream = streamClient.SubscribeAsync([subscription], cancellationToken);
        Task pumpTask = PumpUpstreamAsync(upstream, buffer.Writer, cancellationToken);

        try
        {
            await foreach (MarketDataEvent marketDataEvent in buffer.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (quarantine.IsQuarantined)
                {
                    continue;
                }

                NormalizedTrade? trade = TradeNormalizer.Normalize(marketDataEvent);

                if (trade is null || trade.Symbol != symbol)
                {
                    continue;
                }

                List<(KlineInterval Interval, CandleApplyResult Result)> applied = [];
                string? failureReason = ApplyTradeToEverySeries(seriesByInterval, trade, applied);

                Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

                if (failureReason is not null)
                {
                    quarantine.RecordFailure(failureReason, now);

                    if (quarantine.IsQuarantined)
                    {
                        LogQuarantined(logger, symbol.Value, quarantine.QuarantineReason ?? "unknown");
                    }
                }
                else
                {
                    quarantine.RecordSuccess();
                }

                foreach ((KlineInterval interval, CandleApplyResult result) in applied)
                {
                    if (result.JustClosed is { } closed)
                    {
                        yield return new CandleUpdate(symbol, interval, closed, IsNewlyClosed: true);
                    }

                    yield return new CandleUpdate(symbol, interval, result.Current, IsNewlyClosed: false);
                }
            }
        }
        finally
        {
            await pumpTask.ConfigureAwait(false);
        }
    }

    /// <summary>Applies one trade to every configured series and returns a non-null failure
    /// reason if <em>any</em> series rejected it as out of order — one shared quarantine signal
    /// per trade, not one per series, since every series is fed the identical trade sequence and
    /// would otherwise all fail together and triple-count (for three configured intervals) what
    /// is really a single bad trade.</summary>
    private static string? ApplyTradeToEverySeries(
        Dictionary<KlineInterval, CandleSeries> seriesByInterval, NormalizedTrade trade,
        List<(KlineInterval Interval, CandleApplyResult Result)> applied)
    {
        string? failureReason = null;

        foreach ((KlineInterval interval, CandleSeries series) in seriesByInterval)
        {
            if (TryApplyTrade(series, trade, out CandleApplyResult? result, out string? reason))
            {
                applied.Add((interval, result!));
            }
            else
            {
                failureReason ??= reason;
            }
        }

        return failureReason;
    }

    private static bool TryApplyTrade(CandleSeries series, NormalizedTrade trade, out CandleApplyResult? result, out string? failureReason)
    {
        try
        {
            result = series.ApplyTrade(trade.Price, trade.Quantity, trade.TradeTimeUtc);
            failureReason = null;
            return true;
        }
        catch (OutOfOrderTradeException ex)
        {
            result = null;
            failureReason = ex.Message;
            return false;
        }
    }

    private async Task WarmUpAsync(CandleSeries series, Symbol symbol, KlineInterval interval, CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<Candle> history = await historyClient
                .GetHistoricalCandlesAsync(symbol, interval, options.WarmUpCandleCount, cancellationToken)
                .ConfigureAwait(false);
            series.SeedHistory(history);
        }
        catch (ExchangeRequestException ex)
        {
            // Not fatal: live trades will still build fresh candles from here on, just without
            // historical context until the series accumulates its own.
            LogWarmUpFailed(logger, symbol.Value, interval.Value, ex.Message);
        }
    }

    private static async Task PumpUpstreamAsync(
        IAsyncEnumerable<MarketDataEvent> upstream, ChannelWriter<MarketDataEvent> writer, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (MarketDataEvent marketDataEvent in upstream.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                // DropOldest bounded channels never block a write — this is what keeps the
                // upstream WebSocket read loop from ever stalling on a slow consumer.
                writer.TryWrite(marketDataEvent);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        finally
        {
            writer.TryComplete();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Warm-up failed for {Symbol}/{Interval}: {ErrorMessage}")]
    private static partial void LogWarmUpFailed(ILogger logger, string symbol, string interval, string errorMessage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Backpressure buffer full for {Symbol}; dropped the oldest buffered trade.")]
    private static partial void LogBackpressureDrop(ILogger logger, string symbol);

    [LoggerMessage(Level = LogLevel.Error, Message = "Symbol {Symbol} quarantined: {Reason}")]
    private static partial void LogQuarantined(ILogger logger, string symbol, string reason);
}
