# ADR 0013: Technical Indicator Library

## Status

Accepted

## Context

Stage 11 gave the platform validated, multi-timeframe candles (`Domain.Candles.Candle`). Nothing
yet turns those candles into the trend/momentum/volatility/volume metrics a strategy (stage 22+)
will reason over. Stage 12's objective is a tested library of the standard indicators: SMA, EMA,
RSI, MACD, ADX, ATR, Bollinger Bands, Keltner Channels, Donchian Channels, Ichimoku Kinko Hyo, and
VWAP.

Unlike every prior Binance-integration stage, this one requires no I/O, no port/adapter pair, and
no Service wiring: every indicator is a pure function of an already-fetched candle series. That
absence of infrastructure concerns is itself the first architectural decision this stage makes.

## Decision

### The whole library lives in `Domain.Indicators`, with no Application/Infrastructure/Service changes

`Domain.Audit.AuditChainHasher` (stage 06) already established the precedent this stage follows at
scale: a static, pure, deterministic computation with no I/O belongs in Domain, not in a Service
implementing some Application-layer port. Indicators take a candle series in and return a value
series out — there is nothing here for a port to abstract over, no external system to adapt to,
and therefore nothing for `Service/Program.cs` to register. A future strategy consumes these
calculators as ordinary static-method calls, the same way it would consume `Candle.Create` or
`CandleSeries.ApplyTrade`.

### `IndicatorPoint` is deliberately reused as both final output and internal composition currency

Every single-line indicator (SMA, EMA, RSI, ATR, VWAP) returns `IReadOnlyList<IndicatorPoint>`
(`Timestamp`, `Value`). Rather than invent a separate "raw timestamped series" tuple type for
internal composition, indicators that build on other indicators — MACD's signal line is an EMA of
the MACD line itself; Keltner's bands combine an EMA and an ATR series computed independently — use
that same `IndicatorPoint` type as their intermediate currency, joined by `Timestamp` where two
series with different warm-up lengths need aligning (a `Dictionary<Instant, decimal>` lookup, not a
positional zip, since the two series' first elements don't generally start at the same index).

### Only fully-formed rows are ever emitted — no nullable fields, no zero-filled warm-up rows

Every calculator returns a list shorter than its input once its lookback window is satisfied,
never a same-length list padded with nulls or zeros for the unavailable leading bars. This mirrors
stage 11's fail-closed philosophy (`SymbolQuarantineState`, ADR 0012) applied to indicator warm-up:
an indicator value that isn't backed by enough data yet is not emitted at all, rather than emitted
as a misleading placeholder a careless caller might plot or trade on. `ADX` is the most visible
example — needing two Wilder-smoothing passes, its first value doesn't appear until roughly
`2 × period` bars in, not `period`.

### `RecursiveSmoothing` is shared, internal machinery behind both EMA and Wilder's smoothing

A classic EMA and Wilder's smoothing method (used by RSI, ATR, and ADX's directional-movement
smoothing) are the identical recurrence — seed with a simple average of the first `period` values,
then blend each subsequent value in — differing only in their blend weight (`2/(period+1)` for
EMA, `1/period` for Wilder). `RecursiveSmoothing` implements that recurrence exactly once,
internal to the assembly; `ExponentialMovingAverage` and the public `WilderSmoothing` are both thin
wrappers supplying their own multiplier. This is a two-consumers-today abstraction, not a
speculative one: both callers exist and need the identical edge-case behavior (seed timestamp,
insufficient-data handling) to be correct.

### `WilderSmoothing` is public; every raw series transform (`PriceSeries`) is public too

Rather than bury Wilder's smoothing and the true-range/typical-price transforms as private
implementation details of RSI/ATR/ADX, both are exposed as their own named, independently testable
public primitives in `Domain.Indicators`. A future strategy author reasonably wants "give me the
raw true range series" or "Wilder-smooth this arbitrary series" without necessarily wanting a full
named indicator wrapped around it — the same reasoning `AuditChainHasher.ComputeHash` being public
already established for a lower-level primitive with a specific named consumer.

### Bollinger Bands uses a hand-rolled Newton-Raphson decimal square root

.NET's `Math.Sqrt` only operates on `double`; the master prompt's "decimal for financial values"
rule rules out silently downcasting a price-derived standard deviation through `double` and back.
`BollingerBands.Sqrt` seeds a Newton-Raphson iteration from a `double`-precision initial guess
(fast, close enough to converge quickly) and then refines entirely in `decimal` arithmetic for a
fixed eight iterations — enough for quadratic convergence to settle at full decimal precision for
any price-scale input, verified in tests against a perfect-square variance case where the exact
answer is known.

### Ichimoku Kinko Hyo computes every line at its natural index; displacement is left to the caller

Traditional Ichimoku charting plots the Senkou spans 26 periods forward and the Chikou span 26
periods backward from where they're computed. Implementing that shift here would mean either
inventing timestamps for candles that don't exist yet (forward) or silently discarding the most
recent bars' otherwise-valid values (backward). `IchimokuCloud.Calculate` instead returns every
line's value exactly as of its own bar's timestamp, documented clearly on `IchimokuPoint`; applying
the conventional displacement is a presentation/strategy-layer concern for whoever consumes these
points, not something this library can honestly do without fabricating data.

### VWAP is anchored/cumulative over whatever candle series it's given, with no session concept

`VolumeWeightedAveragePrice` has no notion of "trading day" or "session boundary" — it computes the
standard cumulative volume-weighted average of typical price across the entire input series. A
caller wanting a daily session VWAP passes exactly that session's candles; this indicator doesn't
need to know what a session is to do that correctly, keeping the type reusable for any anchor point
a future caller chooses.

## Consequences

- New `TradingBot.Domain.Indicators` namespace: `IndicatorPoint`, `MacdPoint`,
  `AverageDirectionalIndexPoint`, `BollingerBandsPoint`, `KeltnerChannelPoint`,
  `DonchianChannelPoint`, `IchimokuPoint`, `PriceSeries`, `WilderSmoothing`,
  `RecursiveSmoothing` (internal), `SimpleMovingAverage`, `ExponentialMovingAverage`,
  `RelativeStrengthIndex`, `AverageTrueRange`, `MovingAverageConvergenceDivergence`,
  `AverageDirectionalIndex`, `BollingerBands`, `KeltnerChannel`, `DonchianChannel`,
  `IchimokuCloud`, `VolumeWeightedAveragePrice`.
- `Domain.Primitives.Guard` gained an `int` overload of `AgainstNegativeOrZero`, used by every
  calculator's period-validation.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — no ports,
  no DI registrations, no database migrations, no IPC contract changes. This stage is exclusively a
  Domain-layer pure-computation library.
- 88 new Domain tests across 12 test files (11 indicator/primitive test files plus two new cases on
  the existing `GuardTests`), including hand-verified exact numeric assertions (chosen with
  periods/inputs that keep the underlying decimal arithmetic exact — no repeating fractions — so
  the expected values could be computed by hand rather than by re-running the algorithm under
  test). Full solution: 866 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Placing indicators in `Application.Indicators` instead of `Domain.Indicators`** — rejected: no
  I/O, no port abstraction, and no dependency on anything outside Domain exists anywhere in this
  library; `AuditChainHasher`'s precedent (a pure Domain-layer static utility) applies directly, and
  moving pure computation up a layer for no reason would only add an unnecessary project reference
  hop for every future consumer.
- **A generic `Indicator<TPoint>` abstraction with a common interface across all eleven
  calculators** — rejected: the eleven indicators genuinely have different output shapes (one line,
  three lines, five lines) and different parameter counts; forcing them behind one shared interface
  would either lose type information (boxing every output into an `object`-like envelope) or add
  an abstraction with only one real implementation strategy per shape, which is not simpler than
  eleven independently named static classes.
- **Emitting nullable-valued rows for the full input length instead of a shorter, fully-formed-only
  list** — rejected: matches neither this platform's fail-closed philosophy (ADR 0012) nor how a
  caller would actually want to consume the data; a caller that wants to align indicator output
  against candles by index can still do so via the shared `Timestamp` field.
- **Approximating Bollinger's standard deviation via a `double` round-trip instead of a decimal
  Newton-Raphson square root** — rejected: violates "decimal for financial values" for a
  price-derived quantity, and the fixed-iteration Newton-Raphson approach is not meaningfully more
  code while staying within decimal precision throughout.
