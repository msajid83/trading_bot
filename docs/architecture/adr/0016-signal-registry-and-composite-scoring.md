# ADR 0016: Signal Registry and Composite Scoring

## Status

Accepted

## Context

Stage 02 established `Domain.Signals.Signal` — a state-machine entity carrying a symbol, a raw
`string SourceName`, a direction, a strength, and an expiry — with a doc comment that explicitly
deferred two things to this stage: "Kept as a free-form name in this stage; a typed catalog arrives
with the signal registry (stage 15)," and "the specific families arrive in later stages" (referring
to the technical-indicator, price-action, and microstructure signal producers stages 12-14 have
since built). Stage 15's objective — extensible signal contracts, normalized scoring, freshness,
confidence, rationale, invalidation, configurable weights, and explainable composite scoring — is
exactly that deferred work: the layer that turns the many independent calculators stages 12-14
produced into one coherent, explainable verdict, using the typed catalog `Signal` anticipated.

## Decision

### `Signal` (stage 02) is left unmodified; the new types live alongside it in `Domain.Signals`

Rather than retrofit `Signal`'s constructor or property types — a change that would touch its
existing tests and risk destabilizing a type nothing yet consumes incorrectly — this stage adds
purely new types to the same namespace. `SignalSourceId.Value` is a plain string, so a caller
wanting to construct a `Signal` from a registered, scored source simply passes that value as
`Signal.Create`'s existing `sourceName` argument; no signature change was necessary to fulfill the
"typed catalog" the stage 02 doc comment promised.

### `SignalRegistry` is the single authoritative list of what may influence a composite score

Following the same mutable, lock-protected entity pattern as `MarketData.OrderBook` and
`Candles.CandleSeries`, `SignalRegistry` holds `SignalSourceDefinition`s (ID, category, default
weight) that any current or future signal family registers once. `CompositeScoreCalculator`
treats a reading from an *unregistered* source as untrusted and excludes it — the registry isn't a
mere display-name lookup, it's the gate on what is allowed to move the composite result at all.
This is the "extensible signal contracts" requirement: new families extend the system by
registering, not by this codebase growing a central closed enum every time one is added (the same
open-vocabulary precedent `Exchange.SymbolTradingStatus` and `Account.ExchangeOrderStatus`
established for other exchange-defined or family-defined vocabularies).

### Freshness and invalidation are deliberately two independent gates, not one

A `SignalReading` ages out via `SignalFreshnessEvaluator` comparing its `ObservedAtUtc` against a
caller-supplied max age — this alone handles "the reading is old." Separately, `WithInvalidation`
lets whatever tracks the underlying condition (e.g. a future consumer watching whether the swing
that produced a price-action signal has since broken) mark a reading untrustworthy regardless of
how recently it was observed. A reading can be simultaneously fresh (just computed) and invalidated
(already known wrong) — collapsing these into one flag would lose that distinction, and
`CompositeScoreCalculator` checks both independently, each producing its own stated exclusion
reason in `SignalContribution`.

### Normalized scoring is a small set of named mapping functions, not one generic squashing formula

`SignalNormalization` offers exactly two shapes because that covers every raw indicator/pattern
value stages 12-14 produce: `NormalizeFromRange` for a value with known bounds (RSI's 0-100),
`NormalizeSigned` for an unbounded signed value with a chosen saturation point (a MACD histogram).
Both are simple linear-clamp mappings — no tanh or other transcendental squashing — keeping the
math exact and deterministic in `decimal` arithmetic, consistent with "decimal for financial
values" and with how `Domain.Indicators.BollingerBands` already justified its own deliberately
simple approach to a similar precision tradeoff (ADR 0013).

### A composite score is always producible, weighted by weight × confidence, never `null`

`CompositeScoreCalculator.Calculate` returns a `CompositeScore` even when every reading is
excluded — `Value = 0`, `Direction = Neutral`, and `Contributions` lists every excluded reading
with its reason. This differs from stages 12-14's "return `null` when undefined" convention
deliberately: a composite score is meant to be a single, always-available verdict a future strategy
checks every cycle, and "neutral because nothing trustworthy is currently available" is itself
useful, self-explanatory information via the contributions list — not an error state to special-case
around. Each eligible reading's effective weight is its resolved weight (a
`SignalWeightProfile` override, or the source's registered default) multiplied by its own
confidence, so a low-confidence reading counts for less even at full configured weight — this is
the "configurable weights" requirement composed with "confidence" rather than the two being
unrelated concepts.

### Explainability is structural (a typed contributions list), not a synthesized narrative

`SignalContribution` reports, per reading: whether it was included, its resolved weight and
weighted contribution if so, or a specific exclusion reason if not. This satisfies "explainable
composite scoring" as machine-checkable structured data a future UI or audit trail can render
directly, rather than this Domain layer attempting to generate natural-language explanations —
that presentation concern belongs to whatever later stage builds a UI over this data, not to the
pure scoring calculator itself.

## Consequences

- New additions to the existing `TradingBot.Domain.Signals` namespace (11 files): `SignalCategory`;
  `SignalSourceId`; `SignalSourceDefinition`; `SignalRegistry`; `SignalReading`;
  `SignalFreshnessEvaluator`; `SignalNormalization`; `SignalWeightProfile`; `SignalContribution`;
  `CompositeScore`; `CompositeScoreCalculator`. `Domain.Signals.Signal` and its existing tests are
  unchanged.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — no strategy
  or consuming stage exists yet to wire this into, matching stages 12-14's scope shape; a future
  strategy-framework stage is expected to register each indicator/pattern/microstructure family's
  `SignalSourceDefinition` and feed its output through `SignalReading`/`CompositeScoreCalculator`.
- 63 new Domain tests (8 test files), including a concurrency test proving 100 concurrent
  registrations of distinct source IDs never lose a write, and hand-verified exact-value tests for
  normalization and weighted composite scoring. Full solution: 1036 tests passing, 0 warnings, 0
  errors.

## Alternatives Considered

- **Changing `Signal.SourceName`'s type from `string` to `SignalSourceId`** — rejected: a real,
  if modest, breaking change to an existing tested type with no current consumer to justify the
  churn now; the string-compatible design achieves the same "typed catalog" outcome without it.
- **A single `IsValid` flag collapsing freshness and invalidation into one concept** — rejected:
  loses the real distinction between "this reading aged out" and "this reading was proven wrong by
  a later fact," which matter differently to a future strategy deciding whether to wait for a fresh
  reading versus discard the signal family's current read entirely.
- **Allowing unregistered sources to contribute at a default weight of 1** — rejected: would let
  any caller-constructed `SignalReading` silently influence a composite score without ever
  registering, defeating the point of having a registry as the extensibility and trust boundary at
  all.
- **A generic tanh-based normalization function instead of linear clamping** — rejected: introduces
  a transcendental function with no clean decimal implementation (the same class of problem ADR
  0013 solved for Bollinger's square root, but with no comparable need here — a simple clamp is
  sufficient and exact) for no accuracy benefit this stage's scope requires.
