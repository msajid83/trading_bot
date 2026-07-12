# ADR 0023: Pre-Trade Risk Engine

## Status

Accepted

## Context

Every strategy since stage 17 produces only inert `TradeIntent` data — never an order, never a
Binance call. The master prompt's non-negotiable rule "the risk engine is final authority for
every order" has, until this stage, been true only by construction (there was no execution layer
to be final authority *over*). Stage 22 is where that authority becomes a concrete, testable
component: given any `TradeIntent` a strategy proposes, decide — deterministically, and
explainably — whether it may proceed. The stage's own objective names twelve checks: readiness,
freshness, filters, balance, notional, spread, slippage, reward/risk, expected net edge,
duplicate, schedule, and volatility.

Two design questions had to be resolved before writing any check: (1) does the engine belong in
`TradingBot.Domain`, continuing the pure-library pattern every stage since 12 has used, or does it
need Application/Infrastructure wiring to reach live account/exchange data; and (2) `TradeIntent`
(stage 2) carries no stop-loss/take-profit fields — every strategy computes them internally but
only exposes them via `Rationale` text — so how can a reward-to-risk or expected-net-edge check
evaluate them structurally rather than by parsing prose?

## Decision

### The engine stays in `TradingBot.Domain`, as a pure function over a supplied context

`Risk.PreTradeRiskEngine.Evaluate(PreTradeRiskContext) -> PreTradeRiskEvaluation` takes every
input it needs as data — `TradeIntent`, bot/safety state, `TradingPolicy`/`SafetyCeilings`,
`ExchangeSymbolInfo`, `AccountSnapshot`, order-book levels, candles, signal readings, a regime
classification, open positions, pending intents, an optional trading schedule — rather than
fetching any of it itself. This preserves the "no Binance calls from strategies" pattern one layer
further: `TradingBot.Domain` still has zero project references (verified by
`ArchitectureTests.StrategyPluginSandboxTests`, unchanged by this stage), so the risk engine
itself has no code path to the network either. A future Application-layer evaluation service
(assembling `PreTradeRiskContext` from live ports) is explicitly out of this stage's scope — this
stage delivers the decision logic, not its live wiring, matching the boundary stages 12-21 already
drew between "compute over data" and "fetch the data."

### Every check runs unconditionally; a rejection reports every failing category

`Evaluate` runs all twelve `PreTradeRiskCheckKind` checks on every call and collects every failure,
never short-circuiting on the first — the same "collect every violation" discipline
`Configuration.TradingPolicy.Validate` already established. `PreTradeRiskEvaluation` carries both
the final `RiskDecision` (stage 2) and the full array of twelve `RiskCheckOutcome`s, so an operator
reviewing an approval can see that all twelve were positively confirmed, not merely that none
happened to fail.

### Missing required input fails the owning check closed — with one deliberate exception

Per the master prompt's "missing, stale, conflicting or delayed data must fail closed", every
check whose required input is a nullable `PreTradeRiskContext` field (account snapshot, symbol
info, order book, candles, regime classification, stop/target prices) rejects with
`RiskRejectionReason.DataUnavailable` (or a more specific reason) when that field is absent, rather
than silently skipping the check or letting the engine refuse to run entirely. The single
deliberate exception is `PreTradeRiskCheckKind.Schedule`: an unconfigured `TradingSchedule`
resolves to `TradingSchedule.Unrestricted` (no blackout windows), because an unset schedule is not
itself evidence of an unsafe condition the way a missing account balance or missing regime
classification is — see `TradingSchedule`'s own doc comment for the full reasoning.

### `TradeIntent` gains optional `StopLossPrice`/`TakeProfitPrice`; four strategies now populate them

Reward-to-risk and expected-net-edge cannot be evaluated structurally from prose. `TradeIntent`
gains two new optional trailing `Price?` parameters on `Create` — additive and backward
compatible, the same pattern `StrategyContext` used three times across stages 17-21. Every
directional strategy (`TrendFollowing`, `RangeMeanReversion`, `BreakoutMomentum`, `Scalping`)
already computes a stop and target internally as part of its own trade plan; each now passes those
already-computed values through to `TradeIntent.Create` instead of leaving them only in
`Rationale`. `DollarCostAveraging` had no natural stop/target (an accumulation ladder has no
per-rung invalidation level by design) — rather than leave its intents structurally unable to pass
the reward-to-risk gate, it gains two new configurable parameters, `StopLossPercent`/
`TakeProfitPercent` (defaults 8%/15%), computing a fixed percentage-based stop/target from the
current entry price. This is still fully stateless and rung-independent — it reads only the
current bar's close, never prior fills or P&L — so it does not reopen the anti-martingale guarantee
ADR 0022 established; it merely gives every strategy's intents a real risk boundary the risk engine
can independently verify, rather than trusting a strategy's own self-reported numbers.

### The engine independently computes expected net edge rather than trusting a strategy's own figure

Stages 18-21's strategies already gate their own proposals on a self-computed expected net edge.
The risk engine does not read or trust that number — it independently recomputes reward (from the
intent's own stop/target/reference price) against its own cost model (measured spread plus twice
the account's taker commission rate) and applies its own configurable minimum
(`PreTradeRiskParameters.MinimumExpectedNetEdgeBasisPoints`). "Final authority" means the risk
engine's own math is what gates the trade, not a strategy's self-attestation — a strategy that
computed its edge incorrectly, optimistically, or maliciously does not get a free pass.

### The engine drives `TradeIntent`'s own state machine; the transition history is the audit trail

`Evaluate` calls `TradeIntent.SubmitForRiskEvaluation` at the start and exactly one of
`Approve`/`Reject` at the end, using the intent's own pre-existing (stage 2) lifecycle rather than
inventing a parallel decision-tracking mechanism. This directly satisfies "every important state
transition must be audited" — `TradeIntent.History` (from `StateMachineEntity`) is already an
append-only record of exactly when and why the decision was made, persisted to the durable audit
log by whichever future stage wires up Persistence. It also makes double-evaluation of the same
intent fail closed automatically: `TradeIntent`'s transition table only allows
`PendingRiskEvaluation → Approved/Rejected/Expired` once from `Proposed`, so re-evaluating an
already-decided intent throws `InvalidStateTransitionException` rather than silently producing a
second, possibly different, verdict.

### `RiskRejectionReason` is extended, not replaced

Stage 2 already defined `RiskRejectionReason` as "a coarse, extensible category set" with an
explicit note that the full catalog would arrive in this stage. Ten new members
(`InvalidOrderParameters` through `DataUnavailable`) were added for the check categories that
didn't already have a matching stage-2 reason; the seven original values are unchanged and reused
where they fit (`InsufficientBalance`, `StaleMarketData`, `DisallowedInstrument`, `TradingHalted`).

## Consequences

- New `TradingBot.Domain.Risk` types: `PreTradeRiskCheckKind`, `RiskCheckOutcome`,
  `TradingBlackoutWindow`, `TradingSchedule`, `PreTradeRiskParameters`, `PreTradeRiskContext`,
  `PreTradeRiskEvaluation`, `PreTradeRiskEngine` (8 new files). `RiskRejectionReason` extended with
  10 new members.
- `Domain.TradeIntents.TradeIntent.Create` gains two new optional trailing parameters
  (`stopLossPrice`, `takeProfitPrice`) plus matching properties — backward compatible.
- Four strategies (`TrendFollowingStrategy`, `RangeMeanReversionStrategy`,
  `BreakoutMomentumStrategy`, `ScalpingStrategy`) now pass their already-computed stop/target into
  `TradeIntent.Create`. `DollarCostAveragingStrategy` gains `StopLossPercent`/`TakeProfitPercent`
  parameters and computes a fixed-percentage stop/target per rung.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this stage
  delivers the decision engine only; live-data wiring is deferred to whichever future stage builds
  the Application-layer evaluation service around it.
- New Domain tests: `PreTradeRiskEngineTests` (normal path, boundary-exact reward-to-risk,
  one failure test per check category, duplicate-position/duplicate-intent, schedule blackout,
  volatility regime gradations, TradeIntent lifecycle integration/recovery, and a 50-way concurrent
  evaluation test), `TradingScheduleTests` (blackout window inclusive-start/exclusive-end
  boundaries, multi-window matching). Full existing suite re-run unchanged before adding new tests,
  confirming the `TradeIntent`/strategy extensions introduced no regressions.

## Alternatives Considered

- **An `IRiskCheck` plugin interface per category, mirroring `IStrategy`** — rejected: nothing in
  this stage's objective asks for third-party-pluggable risk checks (unlike strategies, which are
  explicitly a plugin framework per stage 17), and the twelve categories are exhaustively named by
  the objective itself. A closed set of twelve private static methods on one engine class is
  simpler, equally testable, and avoids speculative extensibility this stage doesn't need.
- **Wiring live Application-layer ports (account, exchange, order book) directly into this stage**
  — rejected: every prior Domain-layer stage (12-21) drew the same boundary between "pure
  computation over supplied data" and "fetching that data," and there is no requirement in this
  stage's objective to stand up the live evaluation service; doing so now would be scope creep
  ahead of the execution layer (stage 25) that will actually consume approved intents.
  Rewarding this decision, `PreTradeRiskContext`'s optional fields already fail closed exactly as
  they would with genuinely missing live data, so the eventual Application-layer wiring is a
  drop-in exercise, not a redesign.
- **Trusting each strategy's self-reported expected net edge instead of recomputing it** —
  rejected: "final authority" would be nominal only if the risk engine merely rubber-stamped a
  number strategies already computed; independent recomputation from the intent's own
  stop/target/reference price plus the engine's own cost model is what makes the check meaningful.
- **Leaving `DollarCostAveragingStrategy` without a stop/target so its intents always fail the
  reward-to-risk/expected-net-edge checks** — rejected: this would make the risk engine reject
  every DCA proposal by construction, silently defeating a strategy stage 21 explicitly built and
  tested. A fixed-percentage, per-rung, non-reactive stop/target (still reading no position/fill
  data) gives DCA a real risk boundary without reopening the anti-martingale question ADR 0022
  settled.
