# ADR 0025: Loss, Drawdown, and Circuit Breakers

## Status

Accepted

## Context

Stages 22 and 23 gate and size individual trades before they happen. Stage 24 is the first stage
whose job is to look *backward* at realized performance and decide whether trading should continue
at all — the "runtime circuit breaker" the objective's own name promises. `Configuration.SafetyCeilings.MaxDailyLossPercent`'s doc comment (stage 3) already named this exact stage as its consumer:
"the largest fraction of account equity the bot may lose in one trading day before a circuit
breaker (stage 24) must halt trading." `Safety.SafetyStateMachine` and `Safety.SafetyTrigger`
(stage 2) already model exactly the states and reasons a circuit breaker needs
(`SafetyState.Halted`, `SafetyTrigger.SevereDrawdown`) but nothing before this stage ever produced
those triggers from real trading data.

The objective names eight limit categories (per-trade, daily, weekly, rolling, drawdown,
consecutive-loss, strategy, symbol) and two response mechanisms (cooldowns, lockouts). The central
design questions: how do cooldowns (automatic, time-bounded) differ structurally from lockouts
(operator-only recovery, matching `SafetyStateMachine`'s own "no automatic recovery" design), how
do the two *scoped* categories (strategy, symbol) interact with the *system-wide*
`SafetyStateMachine`, and should this engine actually drive `SafetyStateMachine` at all or merely
recommend.

## Decision

### The engine stays in `TradingBot.Domain`, but — unlike stages 22/23 — it actively drives `SafetyStateMachine` when one is supplied

`CircuitBreakers.CircuitBreakerEngine.Evaluate(CircuitBreakerContext) -> CircuitBreakerEvaluation`
takes closed-trade history, current/peak equity, and configuration as data (same "pure computation
over supplied data" boundary every engine since stage 22 has kept). Unlike
`Sizing.PositionSizingEngine` (which deliberately never touches downstream state),
`CircuitBreakerContext.SafetyMachine` is an optional live reference: a fired system-scoped breaker
calls `Halt`/`ReportDegraded` on it directly, guarded by the machine's own `CanTransitionTo` so an
already-Halted or EmergencyStopped machine is never re-triggered (no exception, no double
transition). This is a deliberate departure from ADR 0024's "sizing never mutates state" stance:
`SafetyStateMachine` and `SafetyTrigger` were built in stage 2 *specifically* anticipating this
consumer, and leaving them unused here would mean the stage delivers analysis nobody acts on.

### Cooldown vs. lockout is a fixed mapping per breaker kind, not a caller choice

`RollingLoss` and `ConsecutiveLoss` are `CircuitBreakerAction.Cooldown` — they map to
`SafetyState.Degraded` and produce an `ActiveCooldown` with a fixed expiry the caller must persist
and feed back into the next evaluation's `CircuitBreakerContext.ActiveCooldowns`. Every other kind
(`PerTradeLoss`, `DailyLoss`, `WeeklyLoss`, `Drawdown`, and the two scoped kinds) is
`CircuitBreakerAction.Lockout` — the system-wide ones map to `SafetyState.Halted`, which
`SafetyStateMachine`'s own design already requires an explicit operator action to leave
(`BeginRecovery`). This mapping is fixed by kind, not exposed as a per-limit configuration choice:
a single catastrophic trade or a full-day loss limit breach warrants a harder stop than a short
run of consecutive small losses, and making severity independently configurable per limit would
let an operator accidentally configure a "5% daily loss ⇒ auto-resume in ten minutes" policy that
defeats the entire point of `SafetyCeilings.MaxDailyLossPercent` being a hard ceiling.

### Weekly is a fixed trailing-7-day window; rolling is fully caller-configured

Both are sliding windows in the same sense, and could have been collapsed into one configurable
"rolling loss" check. They are kept as two distinct checks because the objective names them
separately, and because they serve different purposes in practice: rolling is meant for
short-horizon (hours) intraday-tilt detection with a short auto-expiring cooldown, while weekly is
a longer, calendar-adjacent backstop with no built-in auto-recovery (`Lockout`). Collapsing them
would force one configuration to serve two different response postures.

### Strategy/symbol breakers never touch `SafetyStateMachine`; only system-wide ones do

`SafetyStateMachine`'s own doc comment (stage 2) describes it as tracking "system-wide trading
safety posture" — there is no notion of a per-strategy or per-symbol safety state on that machine,
and inventing one would be redefining a stage-2 type well outside "implement only this stage."
`CircuitBreakerKind.StrategyLoss`/`SymbolLoss` breaches are surfaced only through
`CircuitBreakerEvaluation.HaltedStrategies`/`HaltedSymbols` — a future stage wiring this engine to
`Strategies.StrategyInstance.Pause` (stage 17's existing per-strategy lifecycle control) is the
natural place to actually enforce a scoped halt, not this stage.

### The per-trade check examines only the most recent trade, not trade history

"Per-trade loss limit" means "did *this* trade's loss exceed the ceiling", not "has any trade ever
in history exceeded it" — the latter would re-fire on the same old trade every single evaluation
forever. `CheckPerTradeLoss` looks at the single most recently closed trade by timestamp only.

## Consequences

- `Safety.SafetyTrigger` (stage 2) extended with 5 new members (`DailyLossLimitExceeded` through
  `ConsecutiveLossLimitExceeded`); `SevereDrawdown` (already present) is reused directly for the
  drawdown breaker rather than duplicated.
- New `TradingBot.Domain.CircuitBreakers` namespace (9 files): `CircuitBreakerKind`,
  `CircuitBreakerScope`, `CircuitBreakerAction`, `ClosedTradeOutcome`, `ActiveCooldown`,
  `CircuitBreakerParameters`, `CircuitBreakerContext`, `CircuitBreakerOutcome`,
  `CircuitBreakerEvaluation`, `CircuitBreakerEngine`.
- No changes to `TradeIntent`, `Risk.*`, `Sizing.*`, or any stage 2-23 type other than the
  `SafetyTrigger` extension.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this stage
  delivers the circuit-breaker engine only; live trade-history/equity-curve tracking and
  persisting `ActiveCooldown`s between evaluations are deferred to a future Application-layer
  caller, matching the exact scope shape of stages 22 and 23.
- 29 new Domain tests (`CircuitBreakerEngineTests`) covering one pass/fire pair per breaker kind
  (including the "most recent trade only" per-trade nuance and the "streak broken by a win"
  consecutive-loss nuance), window-boundary exclusion tests for daily/weekly/rolling, scoped
  halts that leave `SystemHaltRequired` false, live `SafetyStateMachine` integration (halt,
  degrade, already-halted no-op, lockout-over-cooldown priority when both fire), a recovery test
  pair (an expired `ActiveCooldown` no longer blocks; a still-active one still does), and a 50-way
  concurrent evaluation test using independent machine instances. Full solution: 1310 tests
  passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Letting the engine also call `Strategies.StrategyInstance.Pause` for scoped breaches** —
  rejected: this stage's `CircuitBreakerContext` has no reference to live `StrategyInstance`
  objects (looking them up by name is an Application-layer registry concern), and inventing one
  here would pull Application-layer wiring into a Domain-layer stage ahead of when it's needed.
- **A single configurable severity (cooldown duration, or "lockout") per limit, rather than a
  fixed mapping per kind** — rejected: this would let an operator configure away exactly the
  hard-stop guarantee `SafetyCeilings.MaxDailyLossPercent` exists to provide; capital preservation
  takes priority over configurability per the master prompt's stated conflict-resolution order.
- **Merging weekly and rolling into one configurable sliding-window check** — rejected: the
  objective names them as two distinct categories, and their intended response postures
  (auto-recovering cooldown for short-horizon rolling vs. operator-lockout for the longer weekly
  backstop) are different enough to warrant separate configuration surfaces.
- **Re-scanning all trade history for the per-trade check instead of only the most recent trade**
  — rejected: this would cause a decade-old large loss to keep re-triggering the breaker on every
  future evaluation, which is not what "per-trade loss limit" means in practice.
