# ADR 0028: Reconciliation, Restart, and Manual Trade Detection

## Status

Accepted

## Context

Every stage since 22 has trusted this platform's own tracked state (`Orders.Order`,
`Positions.Position`) as ground truth once a decision is made. Nothing before this stage ever
checked whether that tracked state still agrees with what the exchange itself reports — and two
concrete ways it can silently drift already had unaddressed hooks waiting since earlier stages.
`Bot.StartupMarker.DetermineIfPreviousShutdownWasUnclean` (stage 5) computes crash detection but
its own doc comment says outright: "acting on it (reconciling positions and orders against the
exchange) is stage 27." `Safety.SafetyTrigger.UnresolvedReconciliationMismatch` (stage 2) has
existed as a named halt reason with nothing that could ever produce it. Stage 27's objective —
"startup/continuous reconciliation, exchange authority, external/manual trade detection, mismatch
handling, cost basis and crash recovery" — is where both of those finally get a consumer.

## Decision

### Exchange authority is structural: every auto-resolvable action updates local state, never the reverse

`ReconciliationAction`'s own values make this the only direction available: `UpdateLocalOrderStatus`,
`RecordExternalTrade`, and `AdjustPositionCostBasis` all describe changing *local* records to match
the exchange. There is no action that would push a locally-held belief back onto the exchange —
`ReconciliationEngine` cannot express "tell the exchange it's wrong" even in principle, which is
the concrete meaning of "exchange authority" rather than merely a policy statement.

### The engine stays a pure `TradingBot.Domain` computation, mirroring every risk-adjacent engine since stage 22

`ReconciliationEngine.Evaluate(ReconciliationContext) -> ReconciliationReport` takes local orders/
positions and exchange-reported orders/balances as data, comparing them without fetching anything
itself — the same boundary `Risk.PreTradeRiskEngine` and `CircuitBreakers.CircuitBreakerEngine`
established. When a mismatch requires system-wide escalation, it drives a supplied
`Safety.SafetyStateMachine` via the pre-existing `SafetyTrigger.UnresolvedReconciliationMismatch`,
guarded by `CanTransitionTo` exactly as `CircuitBreakerEngine` and
`PositionManagement.ProtectiveCoverageVerifier` already do — this stage is the third to follow
that precedent, not a new pattern.

### Crash recovery escalates *any* mismatch, not just non-auto-resolvable ones

`ReconciliationContext.IsStartupReconciliation`/`PreviousShutdownWasUnclean` (the latter is exactly
`StartupMarker.DetermineIfPreviousShutdownWasUnclean`'s output, finally consumed) together force
`SystemHaltRequired` even when every individual mismatch found is auto-resolvable. This is
deliberately more conservative than "just apply the fixes and continue": docs_governance's Test
Strategy names "restart cannot abandon unresolved exposure" as a critical invariant, and after an
unclean shutdown, local state cannot be fully trusted even where it *looks* consistent with the
exchange — a human confirming the reconciliation result before trading resumes is what "cannot
abandon unresolved exposure" means in concrete terms, not a best-effort automatic correction that
might be masking a deeper problem the shutdown left behind.

### Cost basis reconciliation reuses `Position`'s own arithmetic, computed once

`CostBasisReconciler.ApplyExternalFill` mirrors `Position.Increase`'s quantity-weighted average and
`Position.Reduce`'s realized-PnL calculation exactly — deliberately not an independently-derived
formula, because two separately-maintained implementations of the same average-price math is
exactly the kind of drift this whole stage exists to catch. It is a preview, not a mutation:
applying the real correction still means calling `Position.Increase`/`Reduce` with the same fill
data, which independently enforce the position's own invariants (their own guard clauses, their
own locking) rather than trusting a Domain-only preview to have done so. A fill large enough to
flip a position's direction (more sold than the position holds) is refused outright — `Position`
has no "flip" operation, and reconciliation does not invent one; that case is surfaced as
`RequireManualReview` instead of guessing what an automatic direction-flip should look like.

### External/manual trade detection reuses the same comparison, not a separate pass

An exchange order with no matching local `Order` (by `ClientOrderId`) is definitionally the
"external/manual trade" case — no new detection mechanism was needed beyond the same
client-order-id matching the order-state/quantity checks already perform, just interpreted the
opposite direction (an exchange record with nothing local, rather than a local record whose
exchange counterpart looks different).

## Consequences

- New `TradingBot.Domain.Reconciliation` namespace (8 files): `TradeSource`, `MismatchKind`,
  `ReconciliationAction`, `PositionCostBasisAdjustment`, `ReconciliationMismatch`,
  `ReconciliationContext`, `ReconciliationReport`, `CostBasisReconciler`, `ReconciliationEngine`.
- No changes to `Orders.Order`, `Positions.Position`, `Bot.StartupMarker`, or
  `Safety.SafetyTrigger`/`SafetyStateMachine` — every hook this stage needed already existed from
  stages 2 and 5.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this stage
  delivers the reconciliation/detection logic as a pure `TradingBot.Domain` component; actually
  fetching exchange state (via the existing `Account.IAccountClient`) and running reconciliation on
  a startup/continuous schedule is a future Application/Service-layer concern, matching the exact
  scope shape stages 22-24 and 26 already established.
- 26 new Domain tests (`ReconciliationEngineTests`, `CostBasisReconcilerTests`) covering every
  mismatch category (missing exchange order, order state/quantity mismatch, external trade with
  and without a tracked position, the direction-flip refusal, balance mismatch), crash-recovery
  escalation (with and without an unclean shutdown, and with reconciliation not being a startup
  pass at all), live `SafetyStateMachine` integration, a detect-then-correct-then-clean recovery
  sequence, a 50-way concurrent evaluation test, and two tests that cross-validate
  `CostBasisReconciler`'s preview against `Position.Increase`/`Reduce`'s actual results field for
  field. Full solution: 1397 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Having the engine directly call `Order`/`Position` mutation methods to apply corrections** —
  rejected: this would require the engine to hold live references to exactly the right entities
  mid-evaluation and silently mutate them as a side effect of "just checking," which is a much
  larger blast radius for a bug than reporting a `ReconciliationMismatch` a caller then applies
  deliberately, one action at a time, with its own audit trail.
- **An independent cost-basis formula instead of mirroring `Position`'s own math** — rejected
  outright: a second implementation of the same average-price arithmetic is precisely the class of
  bug this stage exists to catch (two sources of truth silently drifting apart), so the preview is
  built to be provably identical to the real thing, verified by direct cross-check tests.
- **Silently capping a direction-flipping external fill to fully close the position** — rejected:
  this discards real information (the leftover flip quantity) and could misrepresent what actually
  happened on the exchange; flagging it for manual review preserves the full picture for an
  operator instead of quietly showing an incomplete one.
- **Treating every startup reconciliation as requiring a halt, unclean shutdown or not** — rejected
  as unnecessarily conservative: a clean shutdown means local state was known-good as of the last
  save, so an auto-resolvable mismatch found on a routine restart (e.g. a fill that arrived in the
  brief gap between the last save and shutdown) doesn't carry the same "state cannot be trusted"
  risk an unclean shutdown does.
