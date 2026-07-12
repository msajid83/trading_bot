# ADR 0015: Order Book Liquidity and Microstructure Signals

## Status

Accepted

## Context

Stages 9 and 11 gave the platform a locally reconciled `OrderBook` and a normalized trade stream
(`NormalizedTrade`). Stage 14's objective is a library of microstructure signals over both: spread,
depth imbalance, order-book slope, trade-flow imbalance, aggressor ratio, wall heuristics, liquidity
concentration, slippage, and data-quality confidence. Like stages 12 and 13, every one of these is a
pure function over already-fetched book/trade data with no I/O, so this stage lives entirely in a
new `Domain.Microstructure` namespace with no Application/Infrastructure/Service changes.

The one requirement in this stage's objective that is qualitatively different from a pure
calculation is "data-quality confidence" — the master prompt's "missing, stale, conflicting or
delayed data must fail closed" rule applied specifically to order-book reads, since every other
signal in this library (spread, imbalance, slope, walls, concentration, slippage) is only
meaningful if the book it was computed from is actually trustworthy.

## Decision

### Calculators operate on plain level/trade lists, not the live `OrderBook`/stream types directly

Every calculator takes `IReadOnlyList<OrderBookLevel>` (as returned by `OrderBook.Bids`/`Asks`) or
`IReadOnlyList<NormalizedTrade>`, never the mutable `OrderBook` object itself. This keeps the whole
library decoupled from `OrderBook`'s locking/reconciliation concerns — a caller takes a consistent
snapshot via the properties `OrderBook` already exposes, then this library reasons over that
snapshot purely, the same separation stage 11's `CandleEngine` established between the mutable
`CandleSeries` and the pure `Domain.Indicators` calculators that consume `Candle` snapshots.

### `AggressorRatio` (trade count) is kept distinct from `TradeFlowImbalance` (trade volume)

These measure genuinely different things: a market with many small buy-initiated trades and one
huge sell-initiated trade shows a high buyer-initiated *fraction* by count while the volume-weighted
imbalance is deeply negative — that divergence between the two metrics is itself a legitimate,
useful signal a strategy might act on, not redundant reporting of the same fact two ways.

### Wall detection uses a relative (per-side, per-call) outlier test, not an absolute size threshold

`OrderBookWallDetector` flags a level as a wall when its quantity is at least `sizeMultiplier`
times the average of every *other* level on the same side, computed fresh for whatever levels the
caller passes in. An absolute size cutoff would need per-symbol tuning (a "wall" on a low-liquidity
altcoin and a wall on BTC/USDT are utterly different absolute sizes); the relative test works
unmodified across symbols and depth-list lengths.

### Liquidity concentration uses the Herfindahl-Hirschman Index, not an arbitrary top-N cutoff

HHI (the sum of squared per-level market shares) is a standard, parameter-free concentration
measure: it doesn't require picking a "top N levels" cutoff the way a simpler ratio would, and its
value range ([1/levelCount, 1]) is directly comparable across order books with different numbers of
levels. Each side's HHI is independently nullable (undefined when that side has zero total volume)
rather than the whole result being all-or-nothing — a caller can still learn something about one
side when the other is temporarily empty.

### `SlippageEstimator` reports exactly what was filled, never an extrapolated price for the rest

Given a requested quantity larger than the book's available depth, `SlippageEstimate.IsFullyFilled`
is `false` and `FilledQuantity`/`AverageExecutionPrice` describe only the portion the book could
actually satisfy — no synthetic price is invented for the unfillable remainder. This mirrors the
fail-closed principle applied throughout this platform (`SymbolQuarantineState`, ADR 0012;
`ChartPatternMatch.ConfirmedAtUtc`, ADR 0014): report what is knowable, flag what isn't, never
fabricate.

### `MicrostructureDataQualityAssessor` treats an empty side or a crossed book as unconditionally `Invalid`

No amount of freshness or depth can compensate for a book with no bids/asks at all, or one where
the best bid is at or above the best ask (a state that should be structurally impossible from a
correctly reconciled `OrderBook`, but this assessor doesn't assume its input necessarily came from
one — it can be called on a manually constructed or otherwise-sourced level list too). Staleness and
thin depth are each independent, additive degradations on top of that baseline validity check —
either alone drops confidence one step (`High` → `Medium`), both together drop it two
(`High` → `Low`) — rather than the whole assessment being a single pass/fail gate, so a caller gets
a graded signal rather than only "trust it" or "don't."

## Consequences

- New `TradingBot.Domain.Microstructure` namespace (20 files): `OrderBookSide`; `BidAskSpread`/
  `SpreadCalculator`; `DepthImbalance`/`DepthImbalanceCalculator`; `OrderBookSlope`/
  `OrderBookSlopeCalculator`; `TradeFlowImbalance`/`TradeFlowImbalanceCalculator`; `AggressorRatio`/
  `AggressorRatioCalculator`; `OrderBookWall`/`OrderBookWallDetector`; `LiquidityConcentration`/
  `LiquidityConcentrationCalculator`; `SlippageEstimate`/`SlippageEstimator`; `DataQualityLevel`/
  `DataQualityAssessment`/`MicrostructureDataQualityAssessor`.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — same scope
  shape as stages 12 and 13.
- 45 new Domain tests (9 test files), including hand-verified exact-value tests for spread, depth
  imbalance, order-book slope (a perfectly linear cumulative-volume fixture), liquidity
  concentration, and slippage estimation. Full solution: 973 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Taking the live `OrderBook` object directly in every calculator, reading `Bids`/`Asks` inside
  each call** — rejected: would call the lock-protected property allocation multiple times per
  analysis pass (one per calculator) instead of once, and would tie this pure library to
  `OrderBook`'s specific API rather than any list of levels a caller might otherwise construct
  (e.g. from a manually built or price-banded subset).
- **A single combined "microstructure snapshot" type computing every signal at once** — rejected:
  the nine signals have different natural inputs (some need only the book, some need trades, some
  need both) and different optional parameters (window sizes, thresholds); bundling them into one
  type would force every caller to pay for signals it doesn't need and to supply parameters for
  metrics it isn't using.
- **An absolute size threshold for wall detection, configurable per symbol** — rejected: would
  require external per-symbol configuration this stage has no mechanism for and no mandate to add;
  the relative test needs no such configuration and generalizes automatically.
- **A single pass/fail boolean for data quality instead of a graded level** — rejected: collapses
  genuinely different situations (mildly stale but deep, vs. both stale and thin) into the same
  signal, discarding information a caller might reasonably want to act on differently.
