# ADR 0012: Market Data Normalization and Candle Engine

## Status

Accepted

## Context

Stages 8-10 gave the platform raw exchange data: REST snapshots, the public trade/depth/kline
WebSocket streams, and authenticated account/user-data feeds. None of it is yet in a shape a
strategy can consume — strategies (stage 22+) reason in candles (OHLCV bars per symbol per
timeframe), not raw trade-by-trade ticks. Stage 11's objective is to close that gap: normalize the
raw trade stream into validated candles, across any number of configured timeframes per symbol,
with warm-up from REST history, bounded retention, strict ordering, backpressure so a slow
downstream consumer can never stall the upstream WebSocket read loop, and a fail-closed response
(quarantine) when a symbol's data stream stops making sense.

Per the master prompt's non-negotiable rules, "missing, stale, conflicting or delayed data must
fail closed" — this stage is the first place that rule has a concrete mechanism to enforce: a
symbol whose trade stream produces repeated ordering violations must stop feeding candles rather
than silently building bars on data nobody trusts.

## Decision

### `Candle` is this platform's own aggregate, deliberately distinct from `MarketData.KlineEvent`

`Domain.MarketData.KlineEvent` (stage 9) is a raw parsed Binance wire message from the
`@kline_<interval>` stream — it exists whether or not this platform ever asks for it, and reflects
Binance's own bar-building. `Domain.Candles.Candle` is a separate type this platform builds itself,
from its own trade stream, for whatever timeframes are actually configured — including timeframes
Binance's kline stream was never subscribed to. Merging the two would tie this platform's own
candle semantics to Binance's specific stream shape; keeping them separate means a future
alternate data source (or a synthetic/backtest feed) can produce the same `Candle` type without
needing to look like a Binance kline message.

### `CandleSeries` mirrors `OrderBook`'s mutable, lock-protected aggregate pattern

Like `OrderBook` (ADR 0010), a `CandleSeries` is a single mutable entity with an internal `Lock`
protecting all state — not an immutable value object — because it is a long-lived, high-frequency,
concurrently-observed in-memory structure (many trades per second updating the currently-open
candle) where allocating a new immutable instance per trade would be wasteful and where multiple
callers (the engine's processing loop and any concurrent readers of `Current`/`History`) must see
a consistent view. Bucket boundaries are computed with the same epoch-aligned floor-division
arithmetic Binance itself uses (`bucketStart = t - (((t % bucketMs) + bucketMs) % bucketMs)`), so
this platform's own 5-minute candles open at the same wall-clock boundaries (:00, :05, :10, ...)
Binance's exchange-side candles do.

### `KlineInterval.TryGetFixedDuration` explicitly excludes month ("M") rather than approximating one

Every Binance interval unit except month has a fixed, unambiguous duration in milliseconds; a
month is 28-31 days depending on which month, so it cannot be epoch-aligned by simple modulo
arithmetic the way every other unit can. Rather than approximate a month as exactly 30 days (a
plausible-looking value that would silently misalign every monthly candle after the first),
`TryGetFixedDuration` returns `false` for month, and `CandleSeries.Create` throws immediately if
asked to track one. Monthly candles are out of scope for this stage; a future stage can add
calendar-aware bucketing deliberately if a strategy ever needs it.

### `SymbolQuarantineState` reuses the stage 04 "N consecutive failures locks out" shape

`OwnerReauthenticationChallenge` (stage 04) established the pattern: repeated failures (there,
authentication attempts) must lock out further attempts rather than allow unlimited retries, and
the lockout does not clear itself — it requires an explicit, deliberate reset.
`SymbolQuarantineState` applies the identical shape to market-data quality: `RecordFailure`
increments a consecutive-failure counter and quarantines the symbol once a configured threshold is
reached; `RecordSuccess` resets the counter but — critically — does **not** un-quarantine an
already-quarantined symbol on a single good data point, since one plausible-looking trade after a
run of bad ones is not proof the stream is trustworthy again. Only an explicit `Reset()` clears
quarantine. This directly implements "missing, stale, conflicting or delayed data must fail
closed": a symbol judged untrustworthy stays that way until something (an operator, or a future
supervisor policy) deliberately says otherwise.

### `CandleEngine` applies one trade to every configured interval before recording one quarantine signal

A `CandleEngine.RunAsync(symbol, intervals, ...)` call configures potentially several
`CandleSeries` (e.g. 1m, 5m, 1h) for the same symbol, fed by the identical trade sequence. A naive
implementation calling `quarantine.RecordFailure`/`RecordSuccess` once per interval per trade would
triple-count (for three configured intervals) what is really a single bad trade. Instead,
`ApplyTradeToEverySeries` applies one trade to every series first, collects a single aggregate
failure reason if *any* series rejected it, and the engine records exactly one
success-or-failure signal per trade regardless of how many timeframes are configured.

### Only `MarketDataStreamKind.AggregateTrade` is subscribed — never also `Trade`

Binance's `@trade` and `@aggTrade` streams can report overlapping fills (an aggregate trade
combines one or more underlying individual trades at the same price/time/taker). Subscribing to
both and feeding both into the same candle volume would double-count. `CandleEngine` subscribes
only to `AggregateTrade`, which is also the lower-volume stream for busy symbols since Binance
itself has already merged same-price-same-taker fills.

### Backpressure: a bounded, drop-oldest channel between the WebSocket read loop and candle building

`CandleEngine` buffers the raw upstream event stream through a
`Channel.CreateBounded<MarketDataEvent>(..., FullMode = DropOldest)`. Writes to a `DropOldest`
bounded channel never block — when full, the oldest buffered item is silently evicted to make room
for the newest. This is what guarantees a slow candle-building consumer can never stall the
upstream WebSocket client's own read loop (which, per ADR 0010, must keep reading to detect gaps
and avoid the connection itself timing out). A dropped trade shows up as reduced-but-still-valid
candle data, not a stalled pipeline — an explicit tradeoff of completeness for pipeline liveness,
logged (`LogBackpressureDrop`) whenever it happens so it is observable rather than silent.

### Warm-up failure is logged and non-fatal; live trades still build fresh candles

`CandleEngine.WarmUpAsync` fetches historical closed candles from `IKlineHistoryClient` before
subscribing to live trades. If that REST call fails (`ExchangeRequestException`, e.g. after
`ResilientHttpRequestExecutor`'s retries are exhausted), the engine logs a warning and proceeds
without historical context rather than refusing to start — a strategy running with a cold history
is still better than a strategy that cannot run at all, and this is a warm-up concern (historical
context), not a live-data-integrity concern the fail-closed quarantine rule is protecting against.

### `Microsoft.Extensions.Logging.Abstractions` is added to `TradingBot.Application` for the first time

`CandleEngine` needs to log warm-up failures, backpressure drops, and quarantine events.
Previously only `TradingBot.Infrastructure` referenced the logging abstraction (ADR 0009); this
stage extends the identical rationale to `Application`: the abstraction only (`ILogger<T>`), never
a concrete provider, resolved via DI to whatever the Service composition root wired up (Serilog).
`Application` remains fully decoupled from that choice.

### `BinanceKlineHistoryClient` parses klines positionally, like stage 9's depth levels

Binance's `GET /api/v3/klines` response is an array of arrays, not an array of objects
(`[openTime, open, high, low, close, volume, closeTime, quoteVolume, tradeCount, ...]`), the same
shape class as the order-book depth levels stage 9 already parsed positionally via `JsonElement`
indexing. `BinanceKlineHistoryClient` follows the identical technique rather than introducing a
named-property DTO that would need brittle custom converter logic for a positional array. Every
returned bar is treated as closed for warm-up purposes, even though Binance's most recent element
can represent a still-forming interval — an accepted, documented minor limitation, since the
engine's own live trades take over building the current bucket regardless of what warm-up seeded.

## Consequences

- New `TradingBot.Domain.Candles` namespace: `Candle`, `CandleSeries`, `CandleApplyResult`,
  `SymbolQuarantineState`, `OutOfOrderTradeException`.
- New `TradingBot.Domain.MarketData` addition: `NormalizedTrade`; `KlineInterval` gained
  `TryGetFixedDuration(out TimeSpan)`.
- New `TradingBot.Application.MarketData` additions: `IKlineHistoryClient` port, `TradeNormalizer`
  (static mapper from `MarketDataEvent` to `NormalizedTrade`, returning `null` for non-trade event
  kinds), `CandleUpdate`, `CandleEngineOptions`, `CandleEngine`.
- `TradingBot.Application.csproj` now references `Microsoft.Extensions.Logging.Abstractions` (the
  abstraction only) for the first time.
- New `TradingBot.Infrastructure.Binance` addition: `BinanceKlineHistoryClient` (implements
  `IKlineHistoryClient` against `GET /api/v3/klines`).
- `Service/Program.cs` registers `IKlineHistoryClient`/`CandleEngineOptions`/`CandleEngine`; nothing
  auto-subscribes at startup — a live candle stream is only built once a future caller enumerates
  `CandleEngine.RunAsync`, matching the same "registered but dormant until called" pattern already
  established for `IMarketDataStreamClient` in stage 9.
- No new database migrations, IPC contracts, or configuration surface — this stage is purely an
  in-memory data-normalization pipeline; candle persistence, if ever needed, is a future stage's
  decision.
- 47 new Domain tests (`Candle`, `CandleSeries`, `SymbolQuarantineState`, `NormalizedTrade`,
  `KlineInterval.TryGetFixedDuration`), 12 new Application tests (`TradeNormalizer`,
  `CandleEngine` end-to-end via fakes), 5 new Infrastructure tests (`BinanceKlineHistoryClient`
  fixture-based mapping plus real-API integration). Full solution: 778 tests passing, 0 warnings,
  0 errors.

## Alternatives Considered

- **Subscribing to both `@trade` and `@aggTrade`, deduplicating by trade ID** — rejected: strictly
  more complex than simply never subscribing to both, for no benefit; `@aggTrade` alone is a
  complete, non-double-counted trade sequence.
- **Blocking (non-drop) backpressure between the WebSocket client and candle building** — rejected:
  would let a slow candle-building consumer stall the upstream read loop, directly undermining ADR
  0010's gap-detection design, which depends on the read loop never stopping.
- **Approximating month-length as 30 days for `TryGetFixedDuration`** — rejected: a
  plausible-but-wrong bucket boundary is worse than an explicit "not supported," since it would
  silently misalign every monthly candle after the first without any error signal.
- **Auto-clearing quarantine after one subsequent successful trade** — rejected: contradicts the
  master prompt's fail-closed data-quality rule; a single good data point after a run of bad ones
  is not sufficient evidence the underlying stream problem is actually resolved.
- **A per-series quarantine signal (one counter per configured interval) instead of one shared
  counter per symbol** — rejected: every configured series receives the identical trade sequence,
  so a per-series counter would count the same underlying bad trade multiple times, reaching the
  quarantine threshold artificially fast when several timeframes are configured.
