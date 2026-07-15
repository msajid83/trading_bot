# ADR 0040: Optional Futures Risk and Execution

## Status

Accepted

## Context

Stage 39's objective — "Implement leverage caps, liquidation distance, maintenance margin,
reduce-only exits, funding-aware edge and Futures circuit breakers" — builds on stage 38's
read-only USDS-M futures foundation (market-data/account adapters, `FuturesTradingGateEvaluator`).
The stage is explicitly marked `Optional` in its filename, and the master prompt's "futures remain
disabled until separately approved" rule still applies: `SafetyCeilings.FuturesTradingPermitted`
has been hard-coded `false` since stage 02.

The stage's own title — "Futures Risk **and Execution**" — raised a genuine scope question:
whether "execution" means building an actual futures order-placement HTTP client (the way stage 25
built one for spot Testnet), or whether it refers to the risk engine's decision of whether an
order *would* execute. The objective line itself names six concepts, none of which is "an
order-placement gateway" or "a Testnet execution client" — contrast this with stage 38's objective,
which explicitly said "adapters." Building a real futures order-placement client now, even
Testnet-only and even while `FuturesTradingPermitted` stays `false`, would add a meaningful new
capability surface (HTTP calls that place real Testnet orders) that the objective's literal wording
does not request, and that spot itself only received in its own dedicated stage (25), separate
from its own risk-engine stage (22). This ADR's decision, consistent with "implement only this
stage": stage 39 delivers the six named risk/circuit-breaker mechanisms as pure, fully-tested
Domain logic, orchestrated by two new Application-layer services against the read-only clients
stage 38 already built — no order-execution client, coordinator, or gateway interface is added.

## Decision

### `FuturesPreTradeRiskEngine` mirrors `Risk.PreTradeRiskEngine`'s shape exactly, scoped to six checks

A `static class` with one `Evaluate` entry point, running every check unconditionally and
collecting every failing category (not just the first) into a `FuturesRiskDecision` — the same
"collect every violation" discipline `Risk.PreTradeRiskEngine`/`Validation.PromotionGate` already
established. `FuturesRiskDecision` reuses `Risk.RiskDecisionOutcome` directly rather than minting a
duplicate three-value enum. The six checks — `Permission`, `SafetyState`, `Leverage`,
`LiquidationDistance`, `MaintenanceMargin`, `FundingAwareEdge` — map directly onto the objective's
five named concepts plus the stage 38 hard gate (`Permission` reuses
`FuturesTradingGateEvaluator.RequiredMarginType`/`RequiredPositionMode` as its source of truth for
what "correct" looks like, avoiding a second copy of those constants).

### `ReduceOnly` is the "reduce-only exits" escape valve, not a seventh check

Rather than a dedicated check, `FuturesOrderRequest.ReduceOnly` changes how the other checks behave:
`Leverage`, `LiquidationDistance`, and `FundingAwareEdge` are entirely exempt for a reduce-only
request (they only guard against taking on *new* risk, and a reduce-only order can only shrink
existing exposure by definition); `SafetyState` and `MaintenanceMargin` are the two "reduce-only
required" gates — each rejects a *non*-reduce-only request when the platform is degraded or the
account's maintenance margin ratio is elevated, but a reduce-only request sails through either
condition. This directly implements the objective's "reduce-only exits": once risk is elevated,
the system's one remaining permitted action is to reduce exposure, never to add to it.

### `FuturesLiquidationCalculator`/`MaintenanceMarginRate`: a documented, single-tier simplification

Binance's real maintenance-margin-rate schedule is tiered by notional bracket, which this codebase
does not model. `FuturesRiskParameters.MaintenanceMarginRate` is a single flat rate (0.5% default)
used both by the liquidation-price estimate and the maintenance-margin check — a deliberate,
explicitly-documented approximation, not a hidden one, consistent with the master prompt's "never
claim guaranteed profit" spirit applied here to risk estimation, not just reward. The liquidation
formula itself (`entryPrice × (1 ∓ 1/leverage ± maintenanceMarginRate)`) is Binance's own published
simplified isolated-margin, one-way-mode formula, ignoring fees and any manually-added margin.

### `FundingAwareEdgeCalculator`: a simple additive model, explicit holding-period input

Funding settles every 8 hours at a typically small rate, so a simple additive model
(`fundingRate × holdingPeriods`, no compounding) is accurate enough at the precision this estimate
is used at. `FuturesOrderRequest.ExpectedHoldingPeriods` is a required, explicit field — no hidden
default — since funding cost scales directly with it, matching "no hidden risk-increasing
defaults." `FuturesOrderRequest.ExpectedGrossEdgeBasisPoints` is nullable at construction (the
factory does not enforce it), with the requirement — mandatory unless `ReduceOnly` — enforced by
`FuturesPreTradeRiskEngine.CheckFundingAwareEdge` at evaluation time instead, mirroring how spot's
`TradeIntent`'s optional stop/target fields are validated by `PreTradeRiskEngine`, not by
`TradeIntent.Create`.

### `FuturesCircuitBreakerEngine`: two account-wide checks, single severity tier

Mirrors `CircuitBreakers.CircuitBreakerEngine`'s shape (pure computation, every check always runs,
every outcome reported) but simplified to one severity tier: unlike spot's cooldown/lockout split,
both `MaintenanceMarginRatio` and `UnrealizedLossRatio` always drive `SafetyState.Halted` when a
`SafetyStateMachine` is supplied — proximity to liquidation is not a condition this platform treats
as "cool down and retry automatically," it requires an explicit operator recovery action, the same
as spot's own drawdown/per-trade-loss breakers. Two new `SafetyTrigger` members
(`FuturesMaintenanceMarginBreach`, `FuturesUnrealizedLossLimitExceeded`) were added rather than
reusing `SevereDrawdown`, since neither concept has a clean spot analog worth conflating with.

### No futures order-execution client, coordinator, or gateway interface — see "Context" above

`FuturesRiskEvaluationService`/`FuturesCircuitBreakerService` (Application layer) fetch live
evidence from stage 38's read-only clients and orchestrate the two new Domain engines — the same
"orchestrate the pure Domain evaluator, never re-implement its logic" pattern
`LiveGating.RolloutReadinessService`/`Futures.FuturesTradingGateService` already established. Both
are registered in DI (so a future stage, tests, or UI can call them) but nothing calls either
automatically — the same "registered but dormant until called" posture stage 38's read-only clients
already have. No production code path in this codebase submits a futures order.

## Consequences

- New `Domain.Futures`: `FuturesOrderRequest`, `FuturesRiskParameters`, `FuturesRiskRejectionReason`,
  `FuturesRiskCheckKind`, `FuturesRiskCheckOutcome`, `FuturesRiskDecision`,
  `FuturesPreTradeRiskEvaluation`, `FuturesPreTradeRiskContext`, `FuturesPreTradeRiskEngine`,
  `FuturesLiquidationCalculator`, `FundingAwareEdgeCalculator`, `FuturesCircuitBreakerKind`,
  `FuturesCircuitBreakerOutcome`, `FuturesCircuitBreakerParameters`, `FuturesCircuitBreakerContext`,
  `FuturesCircuitBreakerEvaluation`, `FuturesCircuitBreakerEngine`.
- `Domain.Safety.SafetyTrigger` gains `FuturesMaintenanceMarginBreach`/
  `FuturesUnrealizedLossLimitExceeded`.
- New `Application.Futures.FuturesRiskEvaluationService`/`FuturesCircuitBreakerService`.
- `Service/Program.cs`: `FuturesRiskParameters.Default`/`FuturesCircuitBreakerParameters.Default`
  and both new services registered as DI singletons; no hosted service added (nothing to poll yet
  — no futures position feed exists to react to on a schedule).
- No changes to `SafetyCeilings.FuturesTradingPermitted` (still hard-coded `false`).
- 59 new tests across Domain (53) and Application (6) covering normal/boundary/failure/concurrency
  paths for both engines, both calculators, and both orchestrating services. Full solution: 2,023
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.

## Alternatives Considered

- **Building a `BinanceFuturesTestnetOrderGatewayClient`/`FuturesOrderExecutionCoordinator` mirroring
  stage 25's spot order-execution wiring** — rejected: the objective's literal wording names six
  risk/circuit-breaker concepts, not an order-placement client; spot itself split "risk engine"
  (stage 22) and "order execution" (stage 25) across two dedicated stages, and this stage's own
  title uses "execution" in the sense of "would this order execute" (the risk decision), not "place
  this order on the exchange."
- **A `FuturesTradeIntent` state-machine aggregate mirroring `TradeIntents.TradeIntent`** —
  rejected: no futures strategy exists anywhere in this codebase yet to produce one; a plain
  immutable `FuturesOrderRequest` record is sufficient for what `FuturesPreTradeRiskEngine` needs
  today, and inventing lifecycle states (Proposed → PendingRiskEvaluation → …) with nothing to
  drive them would be exactly the kind of speculative complexity the coding standards warn against.
- **Modeling Binance's real tiered maintenance-margin-rate schedule** — rejected as unnecessary
  precision for this stage's scope; a single documented flat-rate simplification
  (`FuturesRiskParameters.MaintenanceMarginRate`) is honest about its own limitation and sufficient
  for a conservative risk estimate.
- **A cooldown/lockout severity split for `FuturesCircuitBreakerEngine`, mirroring spot's**  —
  rejected: both futures checks here (maintenance margin ratio, unrealized loss ratio) are
  proximity-to-liquidation signals, which this platform treats as severe enough to always require
  explicit operator recovery, not an automatic cooldown-and-retry.
