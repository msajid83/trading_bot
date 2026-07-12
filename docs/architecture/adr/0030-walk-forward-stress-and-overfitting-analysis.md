# ADR 0030: Walk-Forward, Stress, and Overfitting Analysis

## Status

Accepted

## Context

Stage 28 gave the platform a way to replay a strategy against one fixed slice of history. What it
cannot answer is whether that single replay is *trustworthy* — a backtest that looks profitable on
one historical window can be an artifact of overfitting to that exact window, a lucky trade
sequence, or execution assumptions that quietly flatter the result. Stage 29's objective names
eight distinct techniques for interrogating a backtest's credibility before a strategy is allowed
to progress toward `Configuration.OperatingMode.WalkForward` and beyond: out-of-sample evaluation,
walk-forward analysis, Monte Carlo simulation, stability, sensitivity, regime attribution, stress
testing, and promotion gates. `OperatingMode.WalkForward` has existed as a named mode since stage 3
with no engine behind it until now.

## Decision

### A new `TradingBot.Domain.Validation` namespace, layered entirely on top of `BacktestEngine.Run`

Every engine in this stage treats stage 28's `BacktestEngine.Run(BacktestConfig) -> BacktestResult`
as its inner primitive, calling it once per fold, once per parameter perturbation, or once per
stress scenario, and aggregating the results. Nothing here reimplements backtest mechanics — the
value this stage adds is entirely in *how many times*, and under *what variations*, an existing
backtest is re-run and compared.

### "Out-of-sample" is honestly scoped: disjoint historical folds, not fitted-then-tested folds

The classic walk-forward definition optimizes a strategy's parameters on an in-sample window, then
scores the *fitted* strategy on the following out-of-sample window. This codebase has no parameter
optimizer anywhere — building one was explicitly out of scope for this stage's named techniques,
which describe *validation* methodology, not a search algorithm. `WalkForwardEngine.Run` instead
partitions a candle series into sequential, non-overlapping folds and scores a strategy with fixed,
caller-supplied parameters independently on each one. This still proves something real — whether a
strategy performs consistently across genuinely different historical periods rather than one
favorable window — and the ADR says so plainly rather than implying a fitting step that doesn't
exist. A future stage that adds parameter search can extend `WalkForwardEngine` to re-fit per fold
without changing this stage's shape.

### Folds are scored independently, never chained

Each fold's `BacktestConfig` reuses the template's own `InitialEquity` rather than carrying the
previous fold's ending equity forward. Chaining would make every fold's score depend on every prior
fold's outcome, so one bad early fold would depress every later fold's number even if that later
fold's underlying performance was fine — the opposite of what a walk-forward analysis is for.
Independent scoring is what makes `WalkForwardResult.StabilityScore` (the fraction of folds that
were individually profitable) and `WorstDrawdown` (the single worst per-fold drawdown, not an
average) meaningful, conservative promotion-gate inputs.

### Monte Carlo is the one deliberately stochastic engine in the platform

Every other engine added this stage — `WalkForwardEngine`, `SensitivityAnalyzer`,
`RegimeAttributionAnalyzer`, `StressTestEngine`, `PromotionGate` — is a fixed calculation with no
randomness, continuing stage 28's "no randomness anywhere" position (ADR 0029). Monte Carlo
resampling is different by definition: it exists specifically to characterize the *distribution* of
outcomes a strategy's trade sequence could plausibly have produced, which requires actually drawing
random samples. `MonteCarloEngine.Simulate` takes an explicit `seed` and constructs its own
`Random(seed)` per call — the same PnL sequence, count, and seed always reproduce the same resampled
paths and percentiles, keeping reproducibility a property of the call rather than of ambient state.

### Sensitivity perturbs one numeric strategy parameter and re-runs the whole backtest

`SensitivityAnalyzer.Analyze` reads a parameter's current value out of `BacktestConfig`'s
`StrategyParameterValues` dictionary, multiplies it by `(1 + perturbationFraction)`, and re-runs
`BacktestEngine.Run` with everything else unchanged. A strategy whose final equity swings sharply
for a small nudge to one of its own parameters is a classic overfitting signature: its apparent edge
was likely tuned to one exact value rather than a robust behavior that holds across nearby ones.
`PerturbationFraction` and `PercentChange` are plain `decimal`, not `ValueObjects.Percentage` —
both can be negative or exceed 1, outside `Percentage`'s deliberately bounded [0, 1] range.

### Regime attribution takes an already-computed regime map, not raw candles

`RegimeAttributionAnalyzer.Attribute` accepts a caller-supplied `IReadOnlyDictionary<Instant,
MarketRegime>` rather than invoking `Regime.MarketRegimeClassifier` itself. Classifying a regime
needs its own evidence inputs (stage 16) that are a concern of whatever produced the candle/
indicator data feeding a backtest, not of an attribution step whose only job is grouping trades by
an already-known label. This keeps the analyzer a pure grouping/aggregation function, consistent
with every other engine added this stage.

### Stress scenarios shock price and execution cost independently

A `StressScenario` pairs a (typically worsened) `SimulatedExecutionConfig` with an optional
multiplicative `PriceShockFraction` applied uniformly to every candle's OHLC. Scaling all four
values by the same positive factor preserves `high >= low` by construction, so a shocked candle
never fails `Candle.Create`'s own validation. `StressTestEngine.Run` re-runs the backtest once per
scenario, letting a caller isolate "what if execution got worse" from "what if the price path
itself was worse" or combine both in one scenario.

### The promotion gate is advisory only — it never touches `OperatingMode` itself

`PromotionGate.Evaluate(WalkForwardResult, PromotionCriteria) -> PromotionGateResult` checks every
configured threshold (`MinFolds`, `MinStabilityScore`, `MinAggregateWinRate`, `MaxWorstDrawdown`)
and collects every failing one, mirroring `Risk.PreTradeRiskEngine` and
`Configuration.TradingPolicy.Validate`'s established "report every violation, not just the first"
convention. Like every other engine in this stage, it is a pure function that returns a verdict and
reasons; it does not, and structurally cannot, flip `OperatingMode` itself. Actually advancing a
strategy through the mandated rollout sequence remains a deliberate, human-gated decision made by
whatever layer consumes this result — matching `docs_governance/09_Operational_Safety_Policy.md`'s
requirement that progression through the mode sequence never happen silently or automatically.

## Consequences

- New `TradingBot.Domain.Validation` namespace (15 files): `WalkForwardFold`, `WalkForwardResult`,
  `WalkForwardEngine`, `MonteCarloResult`, `MonteCarloEngine`, `SensitivityResult`,
  `SensitivityAnalyzer`, `RegimeAttributionEntry`, `RegimeAttributionAnalyzer`, `StressScenario`,
  `StressTestResult`, `StressTestEngine`, `PromotionCriteria`, `PromotionGateResult`,
  `PromotionGate`.
- No changes to any stage 2-28 type. `WalkForwardEngine` and `StressTestEngine` construct new
  `BacktestConfig` instances directly via `BacktestConfig.Create` (copying every field off an
  existing "template" config) rather than via a `with` expression, since `BacktestConfig`'s
  properties are `{ get; }`-only and set via its private constructor — consistent with every other
  value-object factory in this codebase.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — matching
  every stage since 22 whose engine needs only data already available in pure `Domain` form.
  Loading real historical candles, wiring a UI around walk-forward/Monte Carlo/stress results, and
  actually acting on a `PromotionGateResult` to advance `OperatingMode` are future Application-layer
  concerns.
- 53 new Domain tests across six test files, one per engine (`WalkForwardEngineTests`,
  `MonteCarloEngineTests`, `SensitivityAnalyzerTests`, `RegimeAttributionAnalyzerTests`,
  `StressTestEngineTests`, `PromotionGateTests`), covering normal, boundary, failure, concurrency,
  and reproducibility/recovery scenarios with hand-verified expected values throughout. Monte Carlo
  tests use single- or equal-valued trade PnL sequences specifically so every resampled draw is
  forced to the same value regardless of which index the seeded `Random` picks — making exact
  expected percentiles hand-verifiable without reimplementing the engine's own random draws inside
  the test. Full solution: 1463 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Building a parameter-fitting optimizer so walk-forward folds genuinely "fit then test"** —
  rejected for this stage: no optimizer exists anywhere in this codebase yet, and building one is a
  substantial, separable concern (search strategy, overfitting-within-the-optimizer risk, runtime
  cost) that deserves its own focused stage rather than being bolted onto walk-forward's first
  version. The current disjoint-fold design still delivers genuine cross-period consistency
  evidence and is documented honestly as a narrower technique than the classic definition.
- **Chaining equity forward across walk-forward folds** — rejected: this would make later folds'
  scores depend on earlier folds' outcomes, letting one bad early fold depress the whole series'
  read even when later folds performed independently well, which works against what a promotion
  decision needs (a conservative, per-fold-independent read of consistency).
- **A seeded PRNG threaded through every engine "for consistency" with Monte Carlo** — rejected:
  every engine besides `MonteCarloEngine` has no genuine source of randomness to model: fold
  partitioning, parameter perturbation, regime grouping, and price shocking are all deterministic
  transformations of already-fixed inputs. Adding an unused seed parameter to them would suggest a
  stochastic behavior that isn't there.
- **Having `RegimeAttributionAnalyzer` classify regimes itself from raw candles** — rejected: this
  would duplicate `Regime.MarketRegimeClassifier`'s evidence-gathering (stage 16) inside an
  analyzer whose only real job is grouping already-known labels, coupling two independently useful
  pieces for no benefit.
- **`PromotionGate` directly setting `OperatingMode`** — rejected: every safety-adjacent engine in
  this codebase (circuit breakers, reconciliation, pre-trade risk) returns a decision for a caller
  to act on rather than mutating global operating state itself; a promotion decision is exactly the
  kind of state transition `docs_governance/09_Operational_Safety_Policy.md` requires to be
  deliberate and human-gated, not something a pure Domain function should be trusted to flip.
