# ADR 0027: Position Management, Protective Exits

## Status

Accepted

## Context

Stage 25 gave the platform the ability to open a position. Nothing before this stage manages one
after it's open — deciding when to close it, tighten its protection, or scale out of it. Stage
26's objective names nine distinct concerns: "stops, targets, trailing, break-even, partial exits,
time stops, protective coverage verification, dust handling and single-owner exits." Several of
these are genuinely stateful in a way the risk/sizing/circuit-breaker engines from stages 22-24
were not: a trailing stop must remember the best price seen since entry, a break-even move must
remember whether it already happened, and a multi-level partial-exit plan must remember which
rungs have already fired. A pure, stateless "evaluate given the full history every time" function
would work but is wasteful and awkward for exactly the invariant that matters most here — a
trailing stop must *never* move backward, which is far more natural to express as "only accept a
tighter candidate than what's already stored" than to re-derive from scratch on every call.

## Decision

### `ProtectiveExitTracker` is a mutable, lock-protected entity — one per position

This follows `Regime.MarketRegimeTracker`'s precedent exactly, not the stateless-engine pattern
`Risk.PreTradeRiskEngine`/`Sizing.PositionSizingEngine`/`CircuitBreakers.CircuitBreakerEngine`
used: those answer a point-in-time question from data supplied fresh each call, but a protective
exit plan has running state (extreme price achieved, whether break-even has fired, which
take-profit rungs are taken) that must persist between evaluations and be safe under concurrent
access — a price-tick handler and a periodic re-evaluation timer can legitimately call
`Evaluate` for the same position at the same time.

### A trailing/break-even stop can only move in the protective direction, enforced structurally

`ApplyIfMoreFavorable` is the single code path that ever changes `CurrentStopPrice`, and it is a
strict comparison against whatever is already stored — a candidate that would loosen protection
(move a long's stop down, a short's stop up) is silently rejected, not merely discouraged by
convention. This makes "never moves backward" a structural guarantee the same way stage 21's
anti-martingale DCA sizing was structural rather than merely tested: there is no code path through
which a worse stop could ever be written.

### Priority order gives "single-owner exits" two independent guarantees

First, `Evaluate` always resolves to at most one action per call: a breached stop (whichever
mechanism moved it there) outranks an untaken take-profit level, which outranks the time stop —
capital preservation before profit-taking before schedule, matching the master prompt's stated
priority order directly. A single large price gap that would satisfy several conditions at once
still produces exactly one decision, never a conflicting pair. Second, `TryClaimExit`/
`ReleaseExit` give at most one caller exclusive rights to *act* on a decision: once claimed,
further `Evaluate` calls return `None` until released, so two racing evaluators (or a retry racing
the original attempt) can never both submit an exit order for the same position — this is the
concurrency half of "single-owner", complementing the logical half above.

### Dust handling bumps a partial exit to a full one rather than leaving an unfillable remainder

When a take-profit level's exit fraction would leave a remaining quantity below the symbol's
`Exchange.LotSizeFilter.MinQty`, the tracker exits the position in full instead of the configured
fraction, flagging `ExitDecision.DustAdjusted` so the caller's explanation trail records why the
requested fraction wasn't honored exactly. Leaving genuine dust behind would create a position
fragment no ordinary order can close, and no future evaluation could ever satisfy either, since
`MinQty` doesn't shrink.

### Protective coverage verification is a cross-position concern, kept separate from the tracker

A single `ProtectiveExitTracker` can answer "is *this* position protected right now"
(`HasActiveProtection`), but "is every open position protected" needs the whole position set —
`ProtectiveCoverageVerifier` is a separate static function over a list of positions and their
(possibly absent) trackers, deliberately not a method on the tracker itself. It reuses
`Safety.SafetyTrigger.MissingProtectiveOrder`, which has existed since stage 2 anticipating
exactly this check, and — mirroring stage 24's `CircuitBreakerEngine` precedent of driving
`Safety.SafetyStateMachine` directly rather than merely reporting — actively halts a supplied
machine when coverage is missing, guarded by the same `CanTransitionTo` check so an
already-Halted/EmergencyStopped machine is never re-triggered.

## Consequences

- New `TradingBot.Domain.PositionManagement` namespace (9 files): `ExitLevel`,
  `TrailingStopConfig`, `BreakEvenConfig`, `TimeStopConfig`, `ProtectiveExitPlan`,
  `ExitActionKind`, `ExitDecision`, `ProtectiveExitTracker`, `ProtectiveCoverageVerifier`.
- No changes to `Positions.Position` or any other stage 2-25 type other than reusing the
  pre-existing `Safety.SafetyTrigger.MissingProtectiveOrder`.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this stage
  delivers the position-management domain model only, matching stages 22-25's scope shape; wiring
  a tracker per live position and feeding it real price ticks is a future Application-layer
  concern.
- 31 new Domain tests (`ProtectiveExitTrackerTests`, `ProtectiveCoverageVerifierTests`) covering
  stop/target/trailing/break-even/time-stop behavior for both long and short positions, the
  never-moves-backward trailing guarantee under both sequential and concurrent price feeds, dust
  bump-to-full, single-owner claim exclusivity (including a 50-way concurrent claim race with
  exactly one winner), a claim-then-release recovery path, and coverage verification including
  live `SafetyStateMachine` integration. One real bug was caught and fixed during test-writing:
  `ProtectiveExitPlan.Create` incorrectly summed all take-profit levels' exit fractions and
  rejected plans exceeding 100%, but each level's fraction is relative to the quantity remaining
  *when it fires*, not the original size — a 50%-then-100% ("take half, then take the rest") plan
  is completely valid and was being wrongly rejected; the check was removed. Full solution: 1371
  tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **A stateless `Evaluate(fullPriceHistory, plan)` function recomputing everything each call** —
  rejected: recomputing the extreme-price-since-entry over a growing history on every tick is
  wasteful, and "never move the stop backward" is far more naturally a structural property of a
  single stored value than an invariant to re-derive and re-verify from scratch every time.
- **Validating that take-profit fractions sum to at most 100%** — rejected (and the initial
  attempt at this was a genuine bug caught by writing the multi-level test): each level's fraction
  is relative to the remaining quantity at fire time, so summing raw fractions across levels
  produces a meaningless number that rejects perfectly valid plans.
- **Making `ProtectiveCoverageVerifier` a method on `ProtectiveExitTracker`** — rejected: a single
  tracker has no visibility into the *other* open positions it isn't managing, so the "every open
  position" check structurally needs the full position/tracker set as input, which only makes
  sense as a free function over that collection.
- **A single flag instead of `TryClaimExit`/`ReleaseExit` (e.g. checking `Evaluate`'s last
  decision was non-None)** — rejected: that would still let two callers each observe the same
  fired decision and both act on it; an explicit claim is the only way to guarantee exclusivity
  under genuine concurrent access rather than merely reduce the race window.
