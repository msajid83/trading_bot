# ADR 0008: Logging, Health, and Diagnostics

## Status

Accepted

## Context

Stage 07 has to give the platform real observability: structured logging with redaction and
correlation IDs, Windows Event Log integration, readiness/liveness probes distinct from the
existing coarse `IsHealthy` flag, diagnostics bundles an operator can hand to support, and
resource monitoring. Everything has to respect the layering rules from ADR 0001/0006 (Domain
depends on nothing; Contracts depends on nothing; Desktop never references the trading core
directly) and the master prompt's "no credentials in logs" and "no direct system clock usage"
rules.

## Decision

### Serilog, wired at the Service composition root

`TradingBot.Infrastructure` gets a `Serilog` core package reference for the enrichers
(`RedactingEnricher`, `CorrelationIdEnricher`) — reusable, framework-referencing components, the
same characterization already applied to DPAPI (stage 04). `TradingBot.Service.Program.cs` owns
sink configuration (console, rolling file as compact JSON, Windows Event Log) and hosts it via
`builder.Logging.AddSerilog(dispose: true)`, following the existing pattern where Program.cs is
the one place allowed to wire concrete infrastructure together. No other stage 01–06 ADR named a
logging framework, so this is the first explicit choice: Serilog over `Microsoft.Extensions.Logging`
providers directly, because structured **and** redacted-at-the-source logging needs an enricher
pipeline that runs once before any sink, which Serilog provides natively and the built-in
provider model does not.

### Redaction is name-based, not value-shape-based

`SensitiveDataRedactor.IsSensitiveName` reuses the exact substring list from
`TradingBot.Application.Configuration.SecretFreeGuard` (stage 03) — `key`, `secret`, `token`,
`password`, `credential`, `apikey`, `privatekey` — so "does this look like a secret" means the
same thing whether the check runs at config-export time or at log-write time. A value-shape
heuristic (flagging long hex/base64 strings) was considered and rejected: the audit chain's own
`EntryHash`/`PreviousEntryHash` fields (stage 06) are exactly that shape and are meant to stay
visible in logs for diagnosability — a shape-based redactor would create a false positive against
the platform's own tamper-evidence data every single time it appeared in a log line.
`RedactingEnricher` runs before every sink (console, file, Event Log) so redaction happens in
exactly one place regardless of which sinks are configured.

### Correlation IDs: `AsyncLocal` scope + IPC round trip, not persisted into the audit log

`ICorrelationIdAccessor` (Application port) / `AsyncLocalCorrelationIdAccessor` (Infrastructure
adapter) is the same "push a scope, read it from anywhere downstream" pattern as
`Serilog.Context.LogContext` or ASP.NET Core's `IHttpContextAccessor`. `Worker` pushes a fresh
`CorrelationId` around each bot-state transition (Running / ShuttingDown / Stopped);
`IpcHealthHostedService` pushes the client-supplied `HealthStatusRequest.CorrelationId` for the
duration of handling that request and echoes it back on `HealthStatusResponse.CorrelationId` — so
an operator can grep the Service's logs for the exact correlation ID their own client-side tooling
logged, without needing to correlate on wall-clock time. Deliberately **not** persisted onto
`AuditEntry`: doing so would mean changing the audit chain's hash formula (extending
`AuditChainHasher.ComputeHash`'s field set) and adding an EF Core migration for comparatively
modest benefit over what correlated log lines already provide — scoped out to keep this stage's
schema surface unchanged from stage 06.

`HealthStatusRequest`/`HealthStatusResponse` carry a plain `Guid`, not the Domain `CorrelationId`
value object — Contracts must stay free of any Domain/Application dependency (ADR 0001/0006), so
the wire type is deliberately the primitive, and `CorrelationId.From(Guid)` reconstitutes the
Domain type only once the value crosses back into Service code.

### Readiness and liveness are separate questions from `IsHealthy`

`IsHealthy` (stage 05) reflects the bot state machine. `IsLive` (via `HeartbeatTracker`, fed by
`Worker`'s once-a-second tick) answers "is the heartbeat loop still progressing" — catching a
deadlock or a silently-exited loop that never reaches an unhealthy bot state. `IsReady` (via
`ReadinessService` aggregating `IReadinessCheck` implementations — `DatabaseReadinessCheck` in
Persistence, `DiskSpaceReadinessCheck` in Infrastructure) answers "are this process's external
dependencies currently reachable". A process can be live and healthy but not ready (database
briefly locked); that distinction is exactly what
docs_governance/09_Operational_Safety_Policy.md's pause/halt triggers ("uncertain connection",
"database/disk ... failure") need surfaced separately, not folded into one boolean.
`ReadinessService.GetReadinessAsync` catches any exception a check throws despite its contract and
converts it to an Unhealthy result — "missing, stale, conflicting or delayed data must fail
closed" applies to the health-probing machinery itself, not just to trading decisions.

### Resource monitoring: since-start CPU average from a single synchronous read, not a background sampling loop

`ProcessResourceMonitor.CaptureAsync` computes CPU usage as total processor time consumed divided
by wall-clock time elapsed since process start (normalized by core count) — a real, non-placeholder
metric obtainable from one synchronous `Process`/`DriveInfo` read, rather than an instantaneous
rate that would require a second background sampling loop and a rolling window. `Worker` calls it
once every 30 heartbeat ticks (~30s) and stores the result in `ResourceSnapshotTracker`, so an IPC
health query reads the latest cached sample instead of triggering a fresh OS-level read on every
request; if no sample exists yet (very early in process life) `IpcHealthHostedService` falls back
to capturing one on demand rather than returning an empty/placeholder value.

### Diagnostics bundles: built and tested, not yet triggerable from the Desktop UI

`DiagnosticsManifestBuilder` (Application) composes readiness, liveness, resource usage,
recent startup-marker history (`IStartupMarkerRepository.GetRecentAsync`, a new method added this
stage), and recent audit entries into one `DiagnosticsManifest` (Domain). `DiagnosticsBundleWriter`
(Infrastructure) serializes it to `manifest.json`, copies the current log files alongside it — no
further redaction needed there, since `RedactingEnricher` already scrubbed sensitive values before
any sink, including the file sink, ever wrote them — and zips the result via `VACUUM INTO`'s
sibling idiom for files, `ZipFile.CreateFromDirectory`. Registered in DI and fully covered by
integration tests against the real file system, but **not** wired to a new IPC message type this
stage: ADR 0006 already decided "Health, not full command/control" for the IPC surface and
explicitly deferred a second message type to stage 33's command/control work; adding one now to
trigger diagnostics export would reopen that decision for a single new capability. The service is
ready for stage 33 (or an operator-invoked tool) to call.

## Bugs found and fixed while building and verifying this stage

1. **A direct `DateTime.UtcNow` read in `ProcessResourceMonitor`.** The first draft computed
   wall-clock elapsed time as `DateTime.UtcNow - process.StartTime.ToUniversalTime()` — a direct
   system clock read in production code, violating the same rule ADR 0006 already fixed once for
   `IpcHealthHostedService`'s uptime calculation. Fixed by deriving "now" from the caller-supplied,
   `TimeProvider`-sourced `Instant` parameter instead; `Process.StartTime` itself is retained as OS
   process metadata (the same category as the already-accepted `Environment.ProcessId`), not a
   "read the current time" call.
2. **Record equality broke on a list-typed DTO property.** `HealthIpcClientServerTests.
   ClientAndServer_RoundTripAHealthRequest` asserted `actual.Should().Be(expected)` on the whole
   `HealthStatusResponse` record; adding `IReadOnlyList<ReadinessCheckDto> ReadinessChecks` broke
   this, because a C# record's compiler-generated equality uses `EqualityComparer<T>.Default` per
   property, which for a list/array property is reference equality, not element-wise — two
   separately-constructed empty lists (one built in-test, one round-tripped through JSON
   deserialization) are never equal. Not a production bug (nothing in production code relies on
   `HealthStatusResponse` equality), but a real test-design trap any future property of a
   collection type on a wire DTO record will hit again. Fixed by switching that assertion to
   FluentAssertions' `BeEquivalentTo` (structural/deep comparison), the correct tool for this
   shape of type.
3. **`PRAGMA integrity_check` was not the only place a "throws instead of returning a bad value"
   surprise could occur.** Not a new bug this stage, but the pattern from ADR 0007 bug 4 recurred
   in spirit: `IReadinessCheck` implementations are documented as "must never throw", and
   `ReadinessService` was built from the start to catch and convert exceptions anyway rather than
   trust that contract — the same "fail closed even if the abstraction is violated" posture ADR
   0007 landed on for backup verification.

## Consequences

- `Directory.Packages.props` gains `Serilog`, `Serilog.Extensions.Hosting`,
  `Serilog.Sinks.Console`, `Serilog.Sinks.File`, `Serilog.Sinks.EventLog`,
  `Serilog.Formatting.Compact`, all pinned to their latest stable versions at the time of writing.
- `HealthStatusRequest`/`HealthStatusResponse` (Contracts) grow new fields — `CorrelationId` on
  both, `IsLive`/`IsReady`/`ReadinessChecks`/`CpuUsagePercent`/`WorkingSetBytes`/`DiskFreeBytes`/
  `DiskTotalBytes` on the response — an additive, backward-compatible wire change (both are
  `required`-annotated records the Service and Desktop already rebuild together).
  `IStartupMarkerRepository` gains `GetRecentAsync`.
- `MainViewModel`/`MainWindow.xaml` (Desktop) bind the new fields, keeping the minimal
  health-display precedent from stage 05 rather than building the full dashboard (still stage
  31/32).
- Manually verified end to end: the built Service emits structured JSON log lines to file and
  human-readable lines to console; correctly detects it isn't running elevated and falls back from
  the Windows Event Log sink to file/console only, without crashing; answers a real IPC health
  query with a correctly echoed correlation ID, `IsLive: true`, `IsReady: true`, two Healthy
  readiness checks (Database, DiskSpace) with real free-space figures, and non-zero CPU/working-set
  readings; and logs a periodic structured resource snapshot roughly every 30 seconds.
- 40 new Domain tests, 18 new Application tests, 35 new Infrastructure tests, 2 new Persistence
  tests (plus 4 more for the new `GetRecentAsync` method), and updated Contracts/Desktop test
  fixtures for the extended DTOs. Full solution: 444 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **`Microsoft.Extensions.Logging` providers directly (Console/EventLog/File providers) instead of
  Serilog** — rejected: the built-in provider model has no single point through which every sink
  can be redacted before writing; achieving the same guarantee would mean redacting at every
  provider's formatter, duplicating the logic `RedactingEnricher` centralizes once.
- **Value-shape-based redaction (regex over long hex/base64 strings)** — rejected (see "Decision"
  above): false-positives on the audit chain's own hash fields, which must stay visible for
  diagnosability.
- **Persisting `CorrelationId` onto `AuditEntry`** — rejected for this stage: would require
  extending the hash formula and a schema migration for a benefit (linking one specific audit
  entry back to a specific IPC request) that correlated structured logs already deliver; revisit
  if a later stage's investigation workflow specifically needs it.
- **A new IPC message type to trigger diagnostics bundle export from the Desktop UI** — rejected
  for this stage per ADR 0006's existing "health, not command/control" boundary; the bundle
  capability is complete and tested, ready for stage 33 to invoke.
- **A periodic background `BackgroundService` for resource sampling** — rejected in favor of
  sampling from within `Worker`'s existing heartbeat loop every 30th tick: avoids a second
  concurrently-running hosted service whose only job is a timer, for a metric cheap enough to
  compute inline.
