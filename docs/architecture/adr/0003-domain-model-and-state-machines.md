# ADR 0003: Domain Model and Explicit State Machines

## Status

Accepted

## Context

Stage 02 requires domain value objects, entities, and *explicit* state machines for bot state,
signals, trade intents, risk decisions, orders, fills, positions, and safety state — with no
Binance calls or trading behavior yet. The non-negotiable safety rules add hard constraints:
strategies may only produce TradeIntents (never orders), the risk engine is the final authority
for every order, all financial values are `decimal`, all timestamps are UTC, the domain must
never read the system clock directly, and every important state transition must be audited.

## Decision

### Shared plumbing: `StateMachineEntity<TState>`

Every stateful entity (`Signal`, `TradeIntent`, `Order`, `Position`, `SafetyStateMachine`,
`BotStateMachine`) derives from `TradingBot.Domain.Primitives.StateMachineEntity<TState>`, which:

- Requires the subtype to declare its own `IReadOnlyDictionary<TState, IReadOnlySet<TState>>` of
  legal transitions — the "explicit" in "explicit state machines". There is no generic engine
  that infers legality; every arrow in every state diagram in this codebase is a line of code.
- Validates every transition and throws `InvalidStateTransitionException` (a `DomainException`)
  on an illegal one — fail-closed by construction, not by convention.
- Appends every transition to an in-memory, append-only `History`, satisfying "every important
  state transition must be audited" at the domain level. Persisting that history to the durable
  audit log is the Persistence layer's job (stage 06).
- Serializes transitions under a private lock, because exchange events and user commands can
  race on the same entity (e.g. a fill and a cancel arriving concurrently for the same order).

### `Instant`: the one place "UTC internally" is enforced

`TradingBot.Domain.Primitives.Instant` wraps `DateTimeOffset` and rejects any value whose
`Offset` isn't `TimeSpan.Zero`. Every "when did this happen" field in the domain is an `Instant`,
and every domain method that needs the current time takes one as a parameter rather than calling
`DateTime.Now`/`DateTimeOffset.UtcNow` itself — the domain layer never reads the system clock,
full stop. Callers (Application/Service) resolve time via `TimeProvider` (already established in
`TradingBot.Service.Worker`, stage 01) and pass an `Instant` in.

### Fill/overfill and position mutation are their own critical sections

`Order.RecordFill` and `Position.Increase/Reduce/Liquidate` each do a read-compute-write over
several fields (filled quantity, average price, realized PnL) spanning more than one call into
the base class's transition lock. During test-writing for this stage, a concurrent-fills test
caught a real lost-update race: two threads could each read the same "before" filled quantity,
both pass the overfill check, and then each overwrite the other's bookkeeping even though the
individual state transitions were themselves atomic. Both types now hold their own private lock
around the entire operation. This is exactly the Test Strategy's "no unsafe balance race"
invariant, verified by `OrderTests.ConcurrentFills_NeverExceedRequestedQuantity` and
`PositionTests.ConcurrentIncreases_NeverLoseAnUpdate`.

### Two independent state machines for "is the process safe to trade"

`BotStateMachine` (process lifecycle: Initializing/Running/Paused/Halted/EmergencyStopped/
ShuttingDown/Stopped) and `SafetyStateMachine` (trading safety posture: Normal/Degraded/Halted/
Recovering/EmergencyStopped) are deliberately separate types. A single running process can have
its safety posture halted (e.g. stale market data) without the process itself needing to stop;
conversely, an emergency stop is reachable directly from *any* state in both machines, and in
both machines the only way out of `EmergencyStopped` requires an explicit, non-automatic
recovery step (`BotStateMachine` even forces a full `ShuttingDown` — resuming trading after an
emergency stop requires a fresh process start, not an in-place transition).

### `TradeIntent` cannot reach `Approved` except through `PendingRiskEvaluation`

The transition table has no edge from `Proposed` directly to `Approved`. This is a structural
enforcement of "the risk engine is final authority for every order" — there is no code path,
buggy or otherwise, that lets a `TradeIntent` become approved without passing through risk
evaluation first.

### Value objects reject invalid values at construction, not downstream

`Symbol`, `Asset`, `Price`, `Quantity`, `Percentage`, and `ClientOrderId` are `readonly record
struct`s with private constructors and a static `Create` factory that validates via the shared
`Guard` helper. A zero price, a negative quantity, or a malformed client order id is a
compile-time-guaranteed impossibility past the factory boundary — no downstream code needs to
re-check it.

## Consequences

- Every state machine's legal-transition table is readable in one place per entity, which is
  also directly what a future audit/compliance review would need to inspect.
- The lock-based concurrency fix means these entities are safe to call from multiple threads
  without an external synchronization mechanism — useful once stage 05's Windows Service starts
  fanning out exchange events and user commands concurrently.
- `TradeIntent`, `Order`, and `Position` carry no reference back to Binance-specific types; they
  are pure domain models that later Infrastructure-layer adapters translate to/from exchange
  wire formats (stage 08-10), keeping the "strategies never call Binance" rule structurally true
  at the type level, not just by convention.
- `RiskDecision` is deliberately *not* a `StateMachineEntity` — it is an immutable snapshot
  record produced once by the risk engine (stage 22). Modeling it as a stateful entity would
  imply a decision can change its mind after the fact, which is not how a risk verdict works.

## Alternatives Considered

- **One shared `IStateMachine` interface with runtime-configured transition tables built by the
  Application layer** — rejected: this would move the transition rules out of the domain and
  into configuration, which conflicts with "explicit state machines" being a domain-layer
  concern and would let a misconfigured Application-layer wiring silently create unsafe states.
- **`decimal` fields directly instead of `Price`/`Quantity` value objects** — rejected: a bare
  `decimal` cannot express "this must be positive" at the type level, so a negative price bug
  would only be caught by a runtime check somewhere downstream instead of being structurally
  impossible.
