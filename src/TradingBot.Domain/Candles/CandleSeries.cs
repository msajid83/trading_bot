using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Candles;

/// <summary>
/// Builds and retains one symbol/interval's candles from a stream of trades: buckets each trade
/// into its epoch-aligned interval window (the same alignment Binance itself uses — a 5m candle
/// always opens at :00/:05/:10/...), closes and archives the previous bucket the moment a trade
/// lands in a new one, and keeps a bounded, oldest-evicted history of closed candles. A per-instance
/// lock protects concurrent <see cref="ApplyTrade"/>/read access, the same pattern as
/// <c>MarketData.OrderBook</c>.
/// </summary>
public sealed class CandleSeries
{
    private readonly Lock _lock = new();
    private readonly List<Candle> _history = [];
    private readonly TimeSpan _bucketDuration;
    private readonly int _maxRetainedCandles;
    private OpenCandle? _current;
    private Instant? _lastTradeTimeUtc;

    private CandleSeries(Symbol symbol, KlineInterval interval, TimeSpan bucketDuration, int maxRetainedCandles)
    {
        Symbol = symbol;
        Interval = interval;
        _bucketDuration = bucketDuration;
        _maxRetainedCandles = maxRetainedCandles;
    }

    public Symbol Symbol { get; }

    public KlineInterval Interval { get; }

    public static CandleSeries Create(Symbol symbol, KlineInterval interval, int maxRetainedCandles)
    {
        if (!interval.TryGetFixedDuration(out TimeSpan bucketDuration))
        {
            throw new ArgumentException(
                $"Interval '{interval}' has no fixed duration (month-based intervals are not supported).", nameof(interval));
        }

        if (maxRetainedCandles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRetainedCandles), maxRetainedCandles, "Value must be strictly positive.");
        }

        return new CandleSeries(symbol, interval, bucketDuration, maxRetainedCandles);
    }

    /// <summary>The candle currently being built from live trades, or <see langword="null"/> if
    /// no trade has been applied yet.</summary>
    public Candle? Current
    {
        get
        {
            lock (_lock)
            {
                return _current?.ToCandle(Symbol, Interval, isClosed: false);
            }
        }
    }

    /// <summary>Closed candles, oldest first, bounded to the configured retention capacity.</summary>
    public IReadOnlyList<Candle> History
    {
        get
        {
            lock (_lock)
            {
                return [.. _history];
            }
        }
    }

    /// <summary>Seeds retained history from a warm-up REST fetch (already-closed candles, oldest
    /// first) — for populating a series with historical context before any live trade has
    /// arrived. Does not affect trade-ordering state; the first live trade starts its own bucket
    /// independently of whatever was seeded.</summary>
    public void SeedHistory(IReadOnlyList<Candle> candles)
    {
        Guard.AgainstNull(candles, nameof(candles));

        foreach (Candle candle in candles)
        {
            if (candle.Symbol != Symbol || candle.Interval != Interval)
            {
                throw new ArgumentException(
                    $"Seeded candle for {candle.Symbol}/{candle.Interval} does not match this series ({Symbol}/{Interval}).",
                    nameof(candles));
            }
        }

        lock (_lock)
        {
            foreach (Candle candle in candles)
            {
                AppendToHistoryUnderLock(candle);
            }
        }
    }

    /// <summary>Applies one trade, bucketing it into its epoch-aligned interval window. Throws
    /// <see cref="OutOfOrderTradeException"/> — leaving the series unmodified — if this trade's
    /// time precedes the last one already applied.</summary>
    public CandleApplyResult ApplyTrade(decimal price, decimal quantity, Instant tradeTimeUtc)
    {
        lock (_lock)
        {
            if (_lastTradeTimeUtc is { } last && tradeTimeUtc.Value < last.Value)
            {
                throw new OutOfOrderTradeException(Symbol, last, tradeTimeUtc);
            }

            _lastTradeTimeUtc = tradeTimeUtc;

            Instant bucketOpen = ComputeBucketOpen(tradeTimeUtc);
            Candle? justClosed = null;

            if (_current is null)
            {
                _current = new OpenCandle(bucketOpen);
            }
            else if (_current.OpenTimeUtc.Value != bucketOpen.Value)
            {
                justClosed = _current.ToCandle(Symbol, Interval, isClosed: true);
                AppendToHistoryUnderLock(justClosed);
                _current = new OpenCandle(bucketOpen);
            }

            _current.ApplyTrade(price, quantity);

            return new CandleApplyResult(_current.ToCandle(Symbol, Interval, isClosed: false), justClosed);
        }
    }

    private Instant ComputeBucketOpen(Instant tradeTimeUtc)
    {
        long bucketMs = (long)_bucketDuration.TotalMilliseconds;
        long tradeMs = tradeTimeUtc.Value.ToUnixTimeMilliseconds();
        long bucketStartMs = tradeMs - (((tradeMs % bucketMs) + bucketMs) % bucketMs);
        return Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(bucketStartMs));
    }

    private void AppendToHistoryUnderLock(Candle candle)
    {
        _history.Add(candle);

        if (_history.Count > _maxRetainedCandles)
        {
            _history.RemoveAt(0);
        }
    }

    /// <summary>Mutable accumulator for the candle currently being built — never exposed outside
    /// the lock; every external read goes through <see cref="ToCandle"/>, which produces an
    /// immutable snapshot.</summary>
    private sealed class OpenCandle(Instant openTimeUtc)
    {
        private decimal _open;
        private decimal _high;
        private decimal _low;
        private decimal _close;
        private decimal _volume;
        private decimal _quoteVolume;
        private long _tradeCount;
        private bool _hasTrade;

        public Instant OpenTimeUtc { get; } = openTimeUtc;

        public void ApplyTrade(decimal price, decimal quantity)
        {
            if (!_hasTrade)
            {
                _open = price;
                _high = price;
                _low = price;
                _hasTrade = true;
            }
            else
            {
                _high = Math.Max(_high, price);
                _low = Math.Min(_low, price);
            }

            _close = price;
            _volume += quantity;
            _quoteVolume += price * quantity;
            _tradeCount++;
        }

        public Candle ToCandle(Symbol symbol, KlineInterval interval, bool isClosed)
        {
            interval.TryGetFixedDuration(out TimeSpan duration);
            Instant closeTimeUtc = Instant.FromUtc(OpenTimeUtc.Value + duration);

            return Candle.Create(
                symbol, interval, OpenTimeUtc, closeTimeUtc, _open, _high, _low, _close, _volume, _quoteVolume, _tradeCount, isClosed);
        }
    }
}
