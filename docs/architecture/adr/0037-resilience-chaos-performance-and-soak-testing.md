# ADR 0037: Resilience, Chaos, Performance, and Soak Testing

## Status

Accepted

## Context

Stage 36's objective — "Test process kills, network loss, revoked key, clock jumps, duplicate/
out-of-order events, disk/database failures, limits, performance and memory soak" — is phrased as
a *testing* objective against eight named failure/load scenarios, not a new-feature objective.
Inspecting the repository first (the same discipline every prior stage in this session has
followed) found that seven of the eight scenarios already had real, working production mechanisms
built across stages 07–35 with either thin or no adversarial/sustained-load test coverage:
bounded-retry-with-backoff WebSocket reconnect and REST retry (stages 09/10/11), fail-closed
readiness checks (stage 08), gap-detecting/resyncable order book reconciliation and bounded
event deduplication (stages 10/11), crash-detecting startup markers (stage 05/07), and
tamper-evident audit-chain verification plus SQLite backup/integrity checking (stage 07). The
eighth — "clock jumps" — had no dedicated mechanism anywhere: `ExchangeClockDriftReadinessCheck`
(stage 09) compares the local clock to Binance's server time, but nothing detects the local system
clock itself moving in an implausible way (backward at all, or a large unexplained forward jump).

## Decision

### `ClockJumpDetector` fills the one genuine gap; everything else is test-only

`Domain.Diagnostics.ClockJumpDetector` is the sole new production mechanism this stage adds — a
small, stateful, pure Domain type that flags any backward movement between consecutive `Observe`
calls (this codebase's `Instant` readings are implicitly assumed monotonically non-decreasing
everywhere — every log line, candle timestamp, and audit entry relies on that) or a forward jump
exceeding a configurable tolerance (a resumed VM, a large NTP correction, a manual clock change —
legitimate causes exist, but the platform should raise an alert rather than silently treat a
multi-minute gap as a normal heartbeat tick). `Application.Diagnostics.ClockJumpMonitor` wires it
to `NotificationDispatcher` (stage 34) exactly the way `Audit.AuditIntegrityMonitor` (stage 35)
wires the audit-chain check to the same pipeline — the fourth time this session has applied the
"detect, then raise a Critical alert through the shared dispatcher" pattern. Unlike
`AuditIntegrityMonitor`'s 30-minute interval (an audit-chain scan is expensive and only meaningful
occasionally), `Service.ClockJumpMonitorHostedService` runs on the same roughly-one-second cadence
`Worker`'s own heartbeat already ticks at — a clock jump is exactly the kind of thing worth
noticing between one heartbeat and the next.

### Every other scenario gets chaos/soak tests against the existing mechanism, not new production code

Per the master prompt's "implement only this stage" instruction and "no placeholder implementation"
rule, building a second retry mechanism or a second dedup strategy to "test resilience" would be
inventing duplicate infrastructure the stage's own objective does not call for. Instead, each
remaining scenario got adversarial coverage against what already exists:

- **Process kills**: `Persistence.Tests.Resilience.StartupMarkerCrashRecoveryChaosTests` simulates
  five consecutive kill-without-clean-shutdown cycles against a real SQLite database, and a
  crash → clean run → crash sequence proving the unclean-shutdown flag correctly resets after a
  genuine recovery, not just after any subsequent run.
- **Network loss / limits**: `Infrastructure.Tests.Resilience.ResilientHttpRequestExecutorChaosTests`
  drives mixed failure sequences (a 429, then a 5xx, then a transport exception, all within one
  call before eventual success) and a 100-call sustained-flakiness soak run;
  `ExponentialBackoffCalculatorChaosTests` proves the shared backoff formula both WebSocket
  reconnect and REST retry depend on never overflows or exceeds its cap even at `int.MaxValue`
  attempts (`Math.Pow(2, attempt-1)` silently overflows to `double.PositiveInfinity` well before
  that, and `Math.Min` against a finite cap must still produce a sane result).
- **Revoked key / cascading failure**: `Application.Tests.Resilience.ReadinessServiceChaosTests`
  combines five simultaneously-failing checks (an Unhealthy-from-thrown-exception revoked-key-style
  check, a disk check, a database check, a Degraded clock-drift-style check, and a bare throw) into
  one probe, and separately proves `OperationCanceledException` from a check propagates rather than
  being swallowed as a fake Unhealthy result — the one case `IReadinessCheck`'s own contract
  deliberately does not convert.
- **Duplicate/out-of-order events**: `Domain.Tests.Resilience.OrderBookChaosTests` exercises the
  full network-loss-then-resync recovery flow (gap detected → fresh snapshot → recovery), a
  same-diff-redelivered-50-times storm, and scrambled arrival order recovered via Binance's own
  documented buffer-and-replay procedure;
  `Application.Tests.Resilience.UserDataEventDeduplicatorSoakTests` runs a 5,000-event burst with
  heavy duplication and proves the bounded-capacity eviction window genuinely evicts (a
  long-evicted event is treated as new again) rather than silently growing unbounded.
- **Disk/database failures**: `Persistence.Tests.Resilience.DatabaseFailureChaosTests` tampers with
  the *live* database directly (not a backup file, which `Backup.SqliteBackupServiceTests` already
  covers) and proves `AuditLogRepository.VerifyChainIntegrityAsync` — the exact dependency
  `AuditIntegrityMonitor` calls in production — detects both a modified row and a deleted row, plus
  a backup attempted against a destination that can never be created (a path whose parent segment
  is an existing file, not a directory).
- **Performance / memory soak**: `Infrastructure.Tests.Resilience.DiskAndResourceMonitorSoakTests`
  and `Application.Tests.Resilience.TradeApprovalQueueSoakTests` run 500–5,000-iteration sustained
  loops against `ProcessResourceMonitor`/`DiskSpaceReadinessCheck` and `TradeApprovalQueue`.

### `TradeApprovalQueue`'s soak test asserts data integrity, not boundedness — by design

Investigating this queue's capacity behavior surfaced a deliberate, correct asymmetry worth naming
explicitly: unlike `Notifications.AlertHistory` or `Account.UserDataEventDeduplicator` (both
capacity-bounded with FIFO eviction), `TradeApprovalQueue` is *not* bounded. Silently evicting a
trade intent still awaiting operator sign-off would be a safety defect — an approved trade
disappearing from the pending-approvals list because a large backlog pushed it out is exactly the
kind of "restart cannot abandon unresolved exposure" failure docs_governance/03_Architecture_
Principles.md warns against. The soak test therefore proves 5,000 concurrently-enqueued entries all
remain retrievable without loss or corruption, not that the queue stays small.

### Exact-boundary disk-space assertions against a real drive were deliberately avoided

An early draft of the disk-space soak test asserted `minimumFreeBytes == ActualFreeBytes()` implies
exactly `Healthy`. This was flaky in practice: background disk activity on a real machine shifts
free space between reading the threshold and running the check, occasionally tipping the boundary
into `Degraded`. The existing `DiskSpaceReadinessCheckTests` already established the pattern of
approximate ratios (~1.5x) for exactly this reason; the new soak coverage follows the same
approach — many repeated/concurrent probes at a threshold far from the boundary — rather than
asserting brittle exact equality against live, uncontrolled system state.

## Consequences

- New `Domain.Diagnostics` additions: `ClockJumpDirection`, `ClockJumpFinding`, `ClockJumpDetector`.
- New `Application.Diagnostics.ClockJumpMonitor`.
- New `Service.ClockJumpMonitorHostedService`; `Program.cs` registers `ClockJumpDetector`
  (5-minute forward-jump tolerance) and `ClockJumpMonitor`, and hosts the new service on a
  ~1-second cadence.
- New `tests/*/Resilience/` folders across Domain, Application, Infrastructure, and Persistence
  test projects (9 new test files), holding chaos/soak coverage distinct from each mechanism's
  existing normal-case unit tests rather than intermixed with them, so a reader can find "what
  happens under sustained/adversarial load" in one predictable place per project.
- 50 new tests covering process-kill cycles, mixed-failure-sequence recovery, cascading readiness
  failure, order-book gap/duplicate/scramble chaos, deduplication soak, live-database tamper
  detection, backup-destination failure, and resource-monitor/queue soak runs. Full solution: 1821
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests. The
  full suite was run twice consecutively to confirm none of the new concurrency/timing-sensitive
  tests are flaky.

## Alternatives Considered

- **Building a second, independent retry/reconnect mechanism specifically to "chaos test"
  resilience** — rejected: the existing `ResilientHttpRequestExecutor`/WebSocket reconnect loops
  and their shared `ExponentialBackoffCalculator` are the real mechanisms; testing them more
  adversarially is the stage's actual objective, not replacing them.
- **A capacity bound on `TradeApprovalQueue` "for consistency" with `AlertHistory`/
  `UserDataEventDeduplicator`** — rejected: those two exist specifically to bound memory for
  high-volume, replayable, order-agnostic data (alerts, exchange events); a pending trade approval
  is neither high-volume nor safely droppable, so bounding it would introduce the exact "abandon
  unresolved exposure on restart/backlog" failure this platform's safety principles forbid.
- **Exact-byte-boundary disk-space assertions against the real temp drive** — rejected after
  observing the resulting flakiness firsthand; approximate-ratio assertions (matching the existing
  `DiskSpaceReadinessCheckTests` convention) are the correct fit for asserting behavior against
  live, uncontrolled system state.
- **A dedicated new console/tool project for "chaos injection"** — rejected: every scenario this
  stage needed to exercise is reachable by constructing adversarial inputs/sequences directly
  against the existing unit under test (a fake HTTP handler, a real temp SQLite database, a
  scrambled-order event list), the same technique every prior stage's test suite already uses; a
  separate injection harness would add infrastructure the objective does not require.
