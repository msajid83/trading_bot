# ADR 0031: Paper Trading and Shadow Mode

## Status

Accepted

## Context

Stage 28 gave the platform a way to replay a strategy against a fixed historical array; stage 29
gave it a way to interrogate whether that replay is trustworthy. Neither can validate a strategy
against genuinely live, streaming market data — a real system that has never processed data one
bar at a time, incrementally, as it happens, carries meaningfully more risk of surprises than one
that has. Stage 30's objective names five things: live-data simulated execution, a separate
simulated ledger, realistic costs, shadow decisions, and no-live-order guarantees.
`Configuration.OperatingMode` already names two modes this stage serves — `Paper` (simulate fills
against live data into a fake ledger) and `LiveShadow` (compute real decisions against live data,
but never act on them) — both of which sit ahead of `Testnet` in the mandated rollout sequence and
had no engine behind them until now.

## Decision

### `PaperTradingEngine` orchestrates the same lower-level engines as `BacktestEngine`, incrementally

`Domain.PaperTrading.PaperTradingEngine.ProcessBar(Candle) -> SimulatedLedgerSnapshot` processes
exactly one newly-closed candle per call, mirroring one iteration of stage 28's
`BacktestEngine.Run` loop: fill any pending entry, evaluate protective exits, propose a new entry
only while flat and not halted, run circuit breakers, record an equity sample. Every fill/fee/exit
calculation is delegated to the exact same `Backtesting.ExecutionSimulator`,
`Sizing.PositionSizingEngine`, `CircuitBreakers.CircuitBreakerEngine`, and
`PositionManagement.ProtectiveExitTracker` stage 23/24/26/28 already built and tested — nothing in
this stage reimplements a fee, spread, slippage, or exit-priority formula a second time. The
per-bar *orchestration sequence* is necessarily written again here rather than shared with
`BacktestEngine.Run`, since the two have genuinely different calling conventions (a pre-loaded
array processed in a batch loop vs. a live stream processed one call at a time); refactoring
stage 28's already-tested, already-committed loop into a form both could share was judged higher
regression risk than the modest duplication of a ~15-line sequencing loop. See Alternatives
Considered.

### A stateful class, not a pure function — genuinely incremental live use requires it

Every prior Domain-layer stage since 22 delivered pure, stateless engines (`Evaluate`/`Determine`/
`Run` over a supplied context, no internal state) with two deliberate exceptions:
`Regime.MarketRegimeTracker` (stage 16) and `PositionManagement.ProtectiveExitTracker` (stage 26),
both of which need to remember state (hysteresis, the current stop price) across repeated calls as
new data arrives live. `PaperTradingEngine` follows that same precedent: it is a `sealed class`
with a `private readonly Lock _lock`, mutable position/pending-order/ledger state, and every
mutating operation guarded by that lock — the same shape `ProtectiveExitTracker` already
established, applied here to a whole simulated trading loop instead of one exit decision.

### The simulated ledger is a standalone type, not fields folded into the engine

`Domain.PaperTrading.SimulatedLedger` exists as its own class specifically so the "separate
simulated ledger" requirement is a structural fact, not just a naming choice: it has no reference
anywhere to `Account.AccountSnapshot`, `Persistence`, or any other real-money balance type, and
`PaperTradingEngine` is its sole mutator. `SimulatedLedgerSnapshot` (the immutable view a caller
actually reads) reuses `Backtesting.BacktestTrade` and `Backtesting.EquityCurvePoint` directly
rather than duplicating equivalent paper-trading-only shapes — both are already generic "one exit
event" / "one equity observation" records with nothing backtest-specific baked into them.

### Shadow mode runs the *real* pre-trade risk pipeline; paper trading deliberately does not

`Domain.PaperTrading.ShadowDecisionEngine.Evaluate` is the one place in this stage that calls
`Risk.PreTradeRiskEngine.Evaluate` — the opposite choice from `BacktestEngine` and
`PaperTradingEngine`, both of which bypass it because most of its twelve checks fail closed
without exchange/account/order-book data those simulations have no faithful way to synthesize
(ADR 0029). Shadow mode's entire purpose is different: proving the real risk and sizing pipeline
behaves correctly against live conditions — real exchange symbol info, a real account snapshot,
real order-book depth — before a strategy is ever trusted with real capital. Running a
simplified or bypassed risk check in shadow mode would defeat that purpose entirely, so this
engine deliberately takes the exact same `Risk.PreTradeRiskContext` a live order would use.

### Shadow mode never constructs an order and never touches a ledger

`ShadowDecisionEngine.Evaluate` returns a `ShadowDecisionRecord` — the `TradeIntent`, the real
`PreTradeRiskEvaluation`, an optional `PositionSizingResult`, and an optional hypothetical fill
price computed via `ExecutionSimulator.SimulateFillPrice` purely for reporting. Nothing in this
engine's signature, return type, or implementation references `Orders.Order`,
`Application.Execution.IOrderGatewayClient`, or `SimulatedLedger` — it is read-only evidence for
an operator to review, never an instruction path. Combined with `TradingBot.Domain` having zero
`ProjectReference`s to `Infrastructure`/`Application` (verified since stage 28's own ADR and
enforced by the existing `TradingBot.ArchitectureTests` suite), neither this engine nor
`PaperTradingEngine` can reach a live exchange even if misused.

## Consequences

- New `TradingBot.Domain.PaperTrading` namespace (5 files): `SimulatedLedger`,
  `SimulatedLedgerSnapshot`, `PaperTradingEngine`, `ShadowDecisionRecord`, `ShadowDecisionEngine`.
- No changes to any stage 2-29 type. `PaperTradingEngine`'s per-bar helpers are close cousins of
  `BacktestEngine`'s private methods by design — same lower-level engine calls, same sequencing —
  but are independently written, not shared code, per the reasoning above.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — matching
  every Domain-layer validation/simulation stage since 22. Actually streaming live candles into a
  `PaperTradingEngine` from a real WebSocket feed, and wiring `ShadowDecisionEngine` to a live
  account/order-book snapshot, are future Application-layer concerns.
- 25 new Domain tests across three files (`SimulatedLedgerTests`, `PaperTradingEngineTests`,
  `ShadowDecisionEngineTests`) covering normal, boundary, failure, concurrency, and recovery
  scenarios with hand-verified expected values throughout; `PaperTradingEngineTests` mirrors
  `BacktestEngineTests`' own scenarios bar-for-bar to prove the incremental and batch paths agree.
  Full solution: 1488 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Refactoring `BacktestEngine`'s private per-bar helpers into a shared internal type both engines
  call** — rejected for this stage: `BacktestEngine` is already committed, tested, production code
  from stage 28; restructuring it purely to avoid ~15 lines of orchestration duplication carries
  real regression risk for a benefit that is more aesthetic than functional, since the actual
  business logic (fees, sizing, circuit breakers, exits) is already shared via direct calls to the
  same lower-level engines. Left as a candidate for a future stage if the two loops drift.
- **Re-running `BacktestEngine.Run` over the full accumulated candle history on every new live bar**
  — rejected: correct and trivially reuses all of stage 28's code with zero duplication, but is
  O(n²) over a session's lifetime — a live paper-trading or shadow session that runs for days or
  weeks would slow down and grow more expensive with every single bar, which is not a acceptable
  trade for a component explicitly meant to run continuously against live data.
- **Giving `PaperTradingEngine` its own bypassed-risk-but-partially-checked pipeline instead of
  reusing `PositionSizingEngine` unmodified** — rejected: sizing math is exactly the kind of
  financial calculation the master prompt's "no hard-coded exchange filters, no hidden
  risk-increasing defaults" rule guards against duplicating; reusing the stage 23 engine verbatim
  is both less code and the only way to guarantee paper-trading sizing never silently drifts from
  what a real order would receive.
- **Having shadow mode also bypass `PreTradeRiskEngine`, matching backtest/paper** — rejected:
  shadow mode's whole reason to exist is validating that pipeline against live conditions before
  trusting it with real capital; bypassing the one thing it exists to test would make the mode
  pointless.
