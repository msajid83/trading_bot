# ADR 0032: Windows Dashboard and Market Scanner

## Status

Accepted

## Context

Stage 31's objective names eleven distinct dashboard concerns: overview, health, balances, P&L,
exposure, regime, scanner, signals, rejected opportunities, breakers, and data-quality status.
`MainViewModel`'s own doc comment (stage 07/08) already flagged this as deferred work: "The full
dashboard (charts, market scanner, strategy controls) is stage 31/32 — this stage's UI surface is
deliberately limited to proving the IPC channel actually works end to end."

Inspecting the current repository state before designing this stage surfaced a hard constraint:
`Worker`'s own doc comment states its heartbeat loop is "scaffolding for later stages' real
orchestration (market data ingestion, strategy evaluation, risk engine, execution)" — no live
strategy/risk/execution loop runs in the Service yet. `TradingBot.Persistence` has no
Orders/Positions/Trades tables, only `AuditLogEntryRow` and `StartupMarkerRow`. `PolicyEngine`
(Application, built stage 06) had no consumer anywhere in `Program.cs`. Eight of this stage's
eleven named panels therefore have no live, continuously-running data source to report on yet —
not because of anything missing in this stage's own scope, but because the pipeline that would
produce that data (a live orchestration loop, persisted trade/position history) is future stages'
work.

## Decision

### Every dashboard field is either genuinely live or explicitly marked unavailable with a reason

`HealthStatusResponse`'s own doc comment already states the governing principle: "an honest,
minimal contract beats a wide one with unpopulated fields." `DashboardSnapshotResponse` applies
that same rule to all eleven panels, not just the ones that happen to have data yet. Overview,
health, and balances are genuinely live (bot state machine, heartbeat, readiness checks, a real
signed Binance account query). The scanner and data-quality panels are real, on-demand candle
fetches. Exposure, P&L, regime, signals, rejected opportunities, and circuit breakers each carry
an explicit `*Available`/`*UnavailableReason` pair explaining exactly why — "no live orchestration
loop is running yet" or "needs an indicator-evidence pipeline not yet wired into the Service" —
rather than a fabricated zero, empty list, or silently omitted field standing in for "not tracked
yet." This is the master prompt's "no placeholder implementations, no fake production logic" rule
applied to a UI-facing contract, not just engine code.

### A second, independent named pipe, not a second message type on the health pipe

`DashboardIpcServer`/`DashboardIpcClient` mirror `HealthIpcServer`/`HealthIpcClient` exactly —
same length-prefixed JSON framing (`IpcFraming`, reused verbatim), same per-current-user ACL, same
accept-loop-survives-a-handler-failure behavior — but listen on their own pipe
(`IpcPipeNames.Dashboard`) rather than multiplexing onto the health channel. A dashboard refresh
does real I/O (a signed account query, several candle fetches) and can legitimately take longer
than a health probe, which only reads in-memory state. Sharing one pipe would let a slow dashboard
request delay or starve a health probe queued behind it — exactly the kind of coupling two
independently-useful channels shouldn't have.

### The Scanner and Data Quality panels are two views over one real fetch, not two live queries

`Domain.ValueObjects` candles fetched for `TradingPolicy.AllowedSymbols` via the already-wired
`IKlineHistoryClient` produce one `ScannerSnapshotEntry` per symbol — price/change/volume for the
scanner panel, freshness/staleness for the data-quality panel. Both dashboard panels read the same
`Scanner` field; `DataQualityAvailable`/`DataQualityUnavailableReason` mirror
`ScannerAvailable`/`ScannerUnavailableReason` exactly. This avoids a second redundant live query
for what is fundamentally the same underlying fact (how fresh and how priced is this symbol right
now), while still giving both named requirements ("scanner" and "data-quality status") their own
distinct dashboard presentation.

### `PolicyEngine` gets its first Service-host consumer, defaulting to the safest posture

`PolicyEngine` existed since stage 06 with no `Program.cs` registration. This stage registers it
as a singleton, constructed from `SafetyCeilings.Default` and `OperatingMode.Simulation` — the
same conservative-base-default posture (`TradingPolicy.ConservativeDefault`'s own `AllowedSymbols:
[]`) every other safety-adjacent default in this codebase already uses. An empty watchlist means
the scanner panel is legitimately empty on a fresh deployment; an operator configures real symbols
through the existing `PolicyEngine.ApplyUserOverride` path, not through anything new added here.
An empty-but-configured watchlist is reported as `ScannerAvailable = true` with an empty list — a
different, more honest state than `false`: the mechanism works, nothing is configured yet.

### One "Refresh" action updates both IPC channels together

`MainViewModel.RefreshAsync` queries health and dashboard independently (two separate `try`/
`catch` blocks, so one channel's failure can't corrupt the other's already-populated state) but
under one operator-facing command. An operator watching this window wants the combined picture on
demand, not two separately-timed refresh buttons for what is, from their perspective, one Service.

## Consequences

- New Contracts.Ipc types (8 files): `DashboardSnapshotRequest`, `DashboardSnapshotResponse`,
  `BalanceDto`, `ScannerEntryDto`, `IDashboardIpcClient`, `DashboardIpcClient`,
  `DashboardIpcServer`, plus `IpcPipeNames.Dashboard`.
- New `TradingBot.Application.Dashboard` namespace (3 files): `DashboardSnapshot`,
  `ScannerSnapshotEntry`, `DashboardSnapshotService` — composes `BotStateMachine`,
  `HeartbeatTracker`, `ReadinessService`, `PolicyEngine`, `IAccountClient`, and
  `IKlineHistoryClient`, all already-existing ports, into one snapshot per request.
- `TradingBot.Service`: new `IpcDashboardHostedService` (mirrors `IpcHealthHostedService`);
  `Program.cs` registers `PolicyEngine` and `DashboardSnapshotService` for the first time.
- `TradingBot.Desktop`: `MainViewModel` extended with dashboard properties and a combined refresh;
  `MainWindow.xaml` restructured into a scrollable, sectioned layout with one panel per dashboard
  concern (`DataGrid`s for balances/scanner/data-quality, status text for the six honestly-
  unavailable panels).
- No changes to any Domain type from a prior stage; no new Persistence tables (exposure/P&L
  reporting on real position/trade history is deferred to whichever future stage adds that
  persistence and a live orchestration loop to populate it).
- 34 new tests across four projects (`DashboardSnapshotServiceTests` — Application, 6;
  `DashboardIpcClientServerTests` — Contracts, 4; `MainViewModelTests` extended — Desktop, +8
  dashboard-specific cases; `FakeAccountClient`/`FakeKlineHistoryClient`/`FakeDashboardIpcClient`
  test doubles), covering normal, boundary, failure, concurrency, and recovery scenarios. Full
  solution: 1506 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at
  9 tests, confirming no forbidden layer dependency was introduced.

## Alternatives Considered

- **Fabricating exposure/P&L/regime/signals/rejected-opportunities/breaker data from empty or
  synthetic inputs** (e.g., running `CircuitBreakerEngine.Evaluate` against an always-empty trade
  history, or classifying a "regime" from a hand-wired evidence stub) — rejected: this would
  produce a dashboard that *looks* complete while silently misrepresenting what the Service
  actually tracks, directly violating "no fake production logic." An honest "not yet available"
  is more useful to an operator than a confidently-wrong number.
- **Building a full indicator-evidence pipeline (ADX/ATR/breakout/range-containment computed live)
  so the regime and signals panels could be genuinely populated this stage** — rejected: no
  ready-made "evidence builder" exists (`MarketRegimeEvidence`'s own doc comment describes it as
  "a caller computes ADX, an ATR ratio, ... however it likes"); wiring that correctly (right
  indicator periods, right evidence packaging) is a substantial, separable piece of work that
  deserves its own focused stage rather than being rushed alongside ten other panels, where a
  subtly wrong wiring would produce a misleading regime read — worse than an honest "unavailable."
- **Persisting a new Orders/Positions/Trades schema in this stage so exposure/P&L could be real**
  — rejected as out of scope: a full trade/position persistence schema, plus the live
  orchestration loop that would actually write to it, is meaningfully larger than "build the
  dashboard" and belongs to whichever future stage adds real order execution orchestration.
- **Multiplexing the dashboard query onto the existing health pipe** — rejected: a dashboard
  refresh does real network I/O (account query, multiple candle fetches) that can legitimately
  take much longer than a health probe's in-memory read; sharing one pipe risks a slow dashboard
  request delaying a health check queued behind it on the same connection sequence.
