# ADR 0017: Market Regime Classifier

## Status

Accepted

## Context

Stages 12-15 gave the platform indicators, price-action structure, microstructure signals, and a
composite scoring layer. None of them answer a question a future strategy needs before choosing
*which* playbook to run at all: is this symbol currently trending, ranging, breaking out,
unusually volatile, or in a state where nothing should be trusted? Stage 16's objective —
deterministic classification of six regimes with confidence and hysteresis — is that missing
layer. Unlike stages 12-15, hysteresis inherently requires memory of the previous verdict, making
this the first pure-Domain addition since stage 11's `CandleSeries`/`OrderBook` that genuinely
needs mutable state rather than a stateless calculator.

## Decision

### Evidence is a small decoupled snapshot, not raw calculator output

`MarketRegimeEvidence` takes plain metrics (an ADX value, +DI/-DI, an ATR ratio, a confirmed-
breakout flag and direction, range containment, data quality, an abnormal-bar flag) rather than
the full result types `Domain.Indicators.AverageDirectionalIndex` or
`Domain.PriceAction.ChannelDetector` produce. This is the same "normalized evidence, not raw
calculator output" shape stage 15's `Signals.SignalReading` established: a caller (a future
Application-layer orchestrator) computes ADX/ATR/breakout/range/data-quality however it likes,
typically via the existing stage 12-14 calculators, and packages the results here. Two existing
vocabulary types are reused directly rather than duplicated — `PriceAction.BreakoutDirection` and
`Microstructure.DataQualityLevel` — since `MarketRegimeEvidence` genuinely means exactly what those
types already mean, and `Domain.PriceAction.DivergenceDetector` (stage 13) already established that
one Domain namespace referencing another's vocabulary type, where one concept truly builds on
another, is an accepted pattern in this codebase.

### `MarketRegimeClassifier.Classify` is a pure, fixed-priority decision tree

Determinism means the same evidence always yields the same verdict — a pure static method with no
external state satisfies that trivially. The priority order is deliberate and safety-first:
`Abnormal` (invalid data quality or an outlier bar range) is checked before everything else,
because no other regime call is trustworthy if the underlying data isn't — the same "missing,
stale, conflicting or delayed data must fail closed" rule stage 14's
`MicrostructureDataQualityAssessor` already applied to order-book reads, now applied to regime
classification. `Breakout` outranks `Trending`/`Volatile` because it is a specific, time-bounded
event a caller likely wants surfaced even when broader trend/volatility metrics also qualify.
`Ranging` is checked only after `Trending` has already failed to qualify, since a low-ADX
range-contained read is meaningless if ADX is actually high.

### Confidence scales with how far the deciding metric is past its threshold, using linear clamping

Each regime that fires from a threshold comparison (`Trending` on ADX, `Volatile` on ATR ratio,
`Ranging` inversely on ADX) reports a confidence that grows from 0 at the threshold to 1 at a
chosen ceiling, via the same linear-clamp technique `Signals.SignalNormalization` already
established in stage 15 — deterministic, exact in `decimal` arithmetic, no transcendental
functions. `Breakout`, `Abnormal`, and `Uncertain` report fixed configurable confidence values
instead, since those three regimes aren't derived from a single scalar metric with a natural
"how far past threshold" reading the way the other three are.

### Hysteresis is N-consecutive-confirmation, isolated in a separate mutable `MarketRegimeTracker`

`MarketRegimeClassifier` itself stays pure and stateless — hysteresis lives entirely in
`MarketRegimeTracker`, a lock-protected mutable entity following the same pattern as
`Candles.CandleSeries` and `Signals.SignalRegistry`. A disagreeing candidate regime must repeat for
`confirmationCount` consecutive evaluations before displacing the currently held one; agreeing
again with the current regime — or a *different* disagreeing candidate arriving mid-count — resets
the pending counter rather than carrying it over, so a metric oscillating near a threshold cannot
accumulate confirmations across multiple different candidate regimes to force a spurious switch.
Separating the pure classification rule from the stateful confirmation policy means a caller who
only wants the instantaneous, hysteresis-free verdict can call `MarketRegimeClassifier.Classify`
directly, while one that wants a stable, non-flickering regime signal for a strategy uses the
tracker — both compose from the same underlying rule.

## Consequences

- New `TradingBot.Domain.Regime` namespace (5 files): `MarketRegime`; `MarketRegimeEvidence`;
  `MarketRegimeClassification`; `MarketRegimeClassifier`; `MarketRegimeTracker`.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — no strategy
  or consuming stage exists yet to wire this into, matching stages 12-15's scope shape; a future
  strategy-framework stage is expected to compute `MarketRegimeEvidence` each evaluation cycle
  (from the existing indicator/price-action/microstructure calculators) and drive a
  `MarketRegimeTracker` per symbol.
- 40 new Domain tests (3 test files, plus a shared evidence-building fixture), including hysteresis
  tests proving a disagreeing candidate is held off until it repeats for the configured
  confirmation count, that reverting to the current regime resets the pending counter, and that a
  *different* disagreeing candidate arriving mid-count restarts rather than accumulates; plus a
  concurrency test on `MarketRegimeTracker`. Full solution: 1076 tests passing, 0 warnings, 0
  errors.

## Alternatives Considered

- **Two-threshold (enter/exit) hysteresis per regime instead of N-consecutive-confirmation** —
  rejected: would require a distinct pair of thresholds per regime-transition-pair (e.g. a
  different band for Trending→Ranging than Ranging→Trending), multiplying the configuration
  surface for a benefit N-consecutive-confirmation already delivers with one parameter; the chosen
  approach also generalizes uniformly across all six regimes without per-transition tuning.
- **Folding hysteresis directly into `MarketRegimeClassifier` as optional state** — rejected: would
  make the "pure, deterministic, same-input-same-output" classifier stateful and harder to test in
  isolation; keeping the pure rule and the stateful confirmation policy as two separate types lets
  each be tested (and reused) independently, and lets a caller opt out of hysteresis entirely by
  calling the classifier directly.
- **Deriving trend direction and regime evidence directly from the stage 12-14 calculator result
  types instead of a decoupled evidence snapshot** — rejected: would make `Domain.Regime` depend on
  the exact shape of `AverageDirectionalIndexPoint`, `ChannelDetector`'s output, and
  `SlippageEstimate`/`BreakoutSignal` simultaneously, coupling this stage's evidence contract to
  implementation details of three other namespaces rather than the small set of facts it actually
  needs to make a decision.
