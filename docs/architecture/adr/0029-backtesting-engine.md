# ADR 0029: Backtesting Engine

## Status

Accepted

## Context

Stages 12-27 built an entire pipeline — indicators, price action, microstructure, regime
classification, strategies, risk, sizing, circuit breakers, order execution, protective exits,
reconciliation — but nothing before this stage could ever exercise a strategy against history to
see how it would have performed. Stage 28's objective is explicit about what "credible" means
here: "deterministic event-driven backtesting with fees, spread, slippage, latency, partial fills,
no look-ahead and reproducibility." Two of those — no look-ahead and reproducibility — are not
features to implement so much as *properties the implementation must not violate*, which shaped
the whole design more than any single mechanic did.

## Decision

### One pure `TradingBot.Domain` engine, no randomness anywhere

`BacktestEngine.Run(BacktestConfig) -> BacktestResult` is a pure static function over pre-loaded
historical candles — the same "compute over supplied data" boundary every risk-adjacent engine
since stage 22 has kept. Every execution-cost mechanic (`ExecutionSimulator`'s fee/spread/slippage/
partial-fill formulas) is a fixed calculation driven only by `SimulatedExecutionConfig`, never a
random draw. This is a deliberate simplification over "seeded PRNG for reproducibility": with no
stochastic component anywhere, reproducibility isn't a property that needs verifying against a
particular seed and platform — the same candles and config produce the same result by construction,
full stop, which is also why <c>Run_SameConfigTwice_ProducesEquivalentResults</c> and the 20-way
concurrent run test both simply assert equality rather than "close enough."

### No look-ahead is structural: a strategy is given a freshly-built prefix, never the full series

At bar index `i`, `IStrategy.Evaluate` receives `candles.Take(i + 1).ToList()` — a new list built
each bar containing bar `i` and nothing after it. There is no reference to the full candle list
anywhere reachable from `StrategyContext`; the data a strategy could look ahead into simply isn't
in scope yet. `Run_StrategyNeverSeesFutureCandles` proves this directly by having a test strategy
record exactly what it was given at each call and asserting the count and final entry match bar
`i` precisely, for every one of ten bars — not a sampling of "it looked fine," a complete proof.

### Protective exits are evaluated against each bar's close only, not intrabar high/low

A bar whose high crosses the take-profit and whose low crosses the stop-loss in the same candle is
genuinely ambiguous without tick-level data — nothing in an OHLC bar says which was touched first.
Rather than guess, `BacktestEngine` evaluates `PositionManagement.ProtectiveExitTracker.Evaluate`
against `bar.Close` only. This is a real, deliberate simplification (a live system, with real
intrabar price ticks, does not have this ambiguity) documented here rather than left as a silent
approximation.

### Position sizing, circuit breakers, and protective exits integrate directly; pre-trade risk does not

`Sizing.PositionSizingEngine`, `CircuitBreakers.CircuitBreakerEngine`, and
`PositionManagement.ProtectiveExitTracker` all need only data a backtest naturally produces:
running equity, closed-trade history, and the intent's own stop/target. Wiring them in was cheap
and directly improves realism. `Risk.PreTradeRiskEngine` (stage 22) is different: most of its
twelve checks fail closed without exchange symbol info, an account snapshot, live order-book
depth, or a regime classification — none of which a backtest has a faithful way to synthesize.
Integrating it without that data would mean either fabricating exchange/account metadata (turning
"backtest against real history" into "backtest against invented infrastructure") or having the
risk engine reject nearly everything by design, making its presence worse than its absence. A
strategy-proposed `TradeIntent` is instead trusted directly — explicitly safe only because
backtesting has zero real capital at risk, the exact reasoning `Configuration.ModeProfiles`
already applies to every no-capital-at-risk operating mode.

### One position at a time, entries only evaluated while flat

A new entry is only proposed when the engine holds no open position and no order is still
pending fill. This mirrors every concrete strategy since stage 18, each of which already commits
to proposing "at most one `TradeIntent` per evaluation" — extending that discipline to the backtest
loop itself keeps the mechanics tractable and the test matrix exhaustively verifiable by hand,
at the cost of not modeling multi-entry averaging strategies (e.g. stage 21's DCA) faithfully in
this stage; see Alternatives Considered.

### Latency delays the *entry* fill; exits are not separately delayed

`SimulatedExecutionConfig.LatencyBars` (minimum 1 — a same-bar fill would itself be a form of
look-ahead) governs how many bars after the decision bar an entry order's fill is attempted, using
that later bar's *open* price as the reference before spread/slippage are applied. Protective
exits fire immediately against the current bar's close instead. This is an intentional asymmetry:
modeling a second latency queue for exits would meaningfully complicate the loop without a
proportionate accuracy gain over what a single, well-understood entry-latency model already
demonstrates for the stage's core "latency" requirement.

## Consequences

- New `TradingBot.Domain.Backtesting` namespace (9 files): `SimulatedExecutionConfig`,
  `BacktestConfig`, `ExitReason`, `BacktestTrade`, `EquityCurvePoint`, `BacktestResult`,
  `ExecutionSimulator`, `BacktestEngine`, plus the reused `Sizing`/`CircuitBreakers`/
  `PositionManagement` types from stages 23/24/26.
- No changes to any stage 2-27 type — every engine this stage integrates was already built to
  accept exactly the data a backtest naturally has.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — matching
  every risk-adjacent Domain-layer stage since 22; loading real historical candles (via the
  existing stage 11 kline-history client) into a `BacktestConfig` is a future Application-layer
  concern.
- 26 new Domain tests (`BacktestEngineTests`, `ExecutionSimulatorTests`) covering the full open →
  manage → close lifecycle for both take-profit and stop-loss exits, fees applied on every fill
  (entry and exit), latency delaying the fill by exactly the configured number of bars, partial
  fills accumulating correctly across multiple bars under a volume constraint, a structural
  no-look-ahead proof, circuit-breaker integration halting further entries after a configured
  consecutive-loss streak, forced closure of a still-open position at the final bar, config
  validation failures, exact-equality reproducibility, and a 20-way concurrent run test. Two real
  bugs were caught and fixed during test-writing: `Order.RecordFill` was being called without
  first transitioning the order through `Accept` (fills are only valid from `Accepted`/
  `PartiallyFilled`, not `Submitted`), and `BacktestResult.TotalFees` originally summed only exit
  trades' fees, silently omitting every entry fill's fee — now tracked as an explicit running
  total threaded through the whole run. Full solution: 1417 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **A seeded PRNG for spread/slippage variability** — rejected: a fixed-formula cost model is
  simpler, and removing randomness entirely is a *stronger* reproducibility guarantee than "the
  same seed produces the same sequence," which still depends on the PRNG algorithm never changing
  across platforms or .NET versions.
- **Evaluating protective exits against intrabar high/low instead of close-only** — rejected as
  the default for this stage: doing so correctly requires resolving which of a stop and a target
  hit first when both fall within one bar's range, which OHLC data cannot answer; close-only
  evaluation is simpler, unambiguous, and explicitly documented as a simplification rather than
  quietly wrong.
- **Integrating `Risk.PreTradeRiskEngine` by synthesizing fake exchange/account/regime data for
  every backtest bar** — rejected: this would make the backtest's realism depend on how good the
  fabricated data was, for a check that would still often fail closed regardless (e.g. no regime
  classifier runs in this stage's loop), providing an illusion of risk-aware backtesting without
  the substance.
- **Supporting multiple simultaneous entries per symbol (e.g. DCA-style averaging)** — rejected for
  this stage: meaningfully more complex position/order bookkeeping for a use case (stage 21's DCA
  strategy) that is itself disabled by default; deferred to a future stage that can give it
  focused design attention rather than bolting it onto the first version of this engine.
