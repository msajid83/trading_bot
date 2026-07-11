# ADR 0007: Persistence, Audit, and Migrations

## Status

Accepted

## Context

Stages 02 and 03 both explicitly deferred durable persistence: `StateMachineEntity.History` and
`PolicyEngine.History` are append-only, but in-memory only (STG02-12, STG03-05). Stage 05's
`StartupMarker` was file-based JSON. Stage 06 has to give the platform a real, durable store —
EF Core + SQLite, per the technology baseline — plus the tamper-evident audit log the master
prompt requires ("every important state transition must be audited") and a backup/restore path
that is actually provable, not just "a file exists".

## Decision

### `IDbContextFactory<TradingBotDbContext>`, not a shared long-lived `DbContext`

`TradingBot.Service.Worker` and `IpcHealthHostedService` (stage 05) both run for the lifetime of
the process; a single shared `DbContext` injected as a singleton would violate `DbContext`'s
"not thread-safe, not meant to be long-lived" contract the moment two hosted services touch it
concurrently. Every repository (`AuditLogRepository`, `StartupMarkerRepository`) takes
`IDbContextFactory<TradingBotDbContext>` and creates a fresh, short-lived context per operation —
Microsoft's documented pattern for exactly this Worker Service shape.

The built-in `Microsoft.EntityFrameworkCore.PooledDbContextFactory<T>` was tried first and
rejected: its IL is present in the referenced assembly, but the type could not be resolved by the
compiler in this EF Core version (not part of the intended public surface for direct
instantiation this way). `TradingBotDbContextFactory` is a small hand-written class implementing
both `IDbContextFactory<TradingBotDbContext>` (runtime use) and
`IDesignTimeDbContextFactory<TradingBotDbContext>` (so `dotnet ef migrations add` works without
spinning up the full DI container) — one class serving both call paths, rather than two.

### Audit chain: SHA-256 hash chaining over length-prefixed fields, not a delimiter join

`AuditChainHasher.ComputeHash` links each `AuditEntry` to its predecessor by hashing
`(sequenceNumber, entryType, payload, occurredAtUtc, previousEntryHash)`. See "Bugs found" below
for why the encoding is length-prefixed (`{utf8ByteLength}:{value}` per field) rather than
delimiter-joined — this is not a stylistic choice, it closes a real hash-collision vulnerability
that would have let two different audit entries hash identically.

`AuditChainVerification` (the result type) lives in `TradingBot.Domain.Audit`, not duplicated
between the repository and the backup verifier. Both `AuditLogRepository.VerifyChainIntegrityAsync`
(checking the live database) and `SqliteBackupService.VerifyBackupIntegrityAsync` (checking a
restored backup) call the same `AuditChainHasher.VerifyChain` — the chain-walking logic exists in
exactly one place, in the Domain layer, where it has no I/O dependency and is trivially unit
testable.

`AuditEntry` has no `init` accessors, matching the established pattern from `TradingPolicy` and
`RiskDecision` (stages 02/03): an audit entry that could be mutated via `with` after construction
would defeat the entire point of tamper evidence at the type level, before the hash chain even
comes into play.

### Append-only race safety: transactional read-tail-then-insert, not an in-process lock

`AuditLogRepository.AppendAsync` opens a DB transaction, reads the current tail row, computes the
next entry linked to it, and inserts — relying on the `SequenceNumber` primary key (explicitly
`ValueGeneratedNever`, assigned by the repository) to make a losing concurrent append fail with a
`DbUpdateException` rather than silently corrupt the chain with two entries claiming the same
sequence number. This mirrors the concurrency-safety principle from ADR 0003
(`Order.RecordFill`/`Position.Increase`) but at the persistence boundary instead of the domain
entity boundary — the earlier design (a `SemaphoreSlim` guarding one shared `DbContext` instance)
was abandoned specifically because moving to `IDbContextFactory` per-call already removes the
single-shared-mutable-state problem the semaphore existed to solve; the transaction is what
protects correctness now, not in-process serialization, so it holds even if the Service is ever
scaled to multiple processes against the same database file.

`AppendAsync_ConcurrentAppends_ProduceAValidUnbrokenChain` proves this directly: 20 concurrent
appends, some of which are expected and allowed to throw `DbUpdateException`, and the assertion is
that whatever subset actually committed forms one valid, gapless, correctly-linked chain.

### Backup: `VACUUM INTO`, verified by reopening the file independently

`SqliteBackupService.BackupAsync` uses SQLite's `VACUUM INTO` rather than a raw file copy —
`VACUUM INTO` produces an internally consistent, compacted snapshot even while the live database
is open for writes elsewhere; a raw file copy of a SQLite file that's mid-write has no such
guarantee. `VerifyBackupIntegrityAsync` is deliberately the other half of the same operation, not
optional tooling bolted on afterward: it opens the backup file as an independent
`SqliteConnection` (never the live connection), runs `PRAGMA integrity_check`, and then loads and
verifies the audit chain within it. A backup that "exists" but was never opened and checked is not
a backup the platform can actually trust during an incident.

## Bugs found and fixed while building and verifying this stage

All three were caught by writing and running real tests (not anticipated in advance), consistent
with the "manual + automated verification" pattern this project has followed since stage 02:

1. **Hash collision in `AuditChainHasher.ComputeHash` (security-relevant).** The original
   encoding joined fields with `'\n'` as a plain delimiter:
   `string.Join('\n', sequenceNumber, entryType, payload, timestamp, previousHash)`. A test
   written specifically to probe field-boundary ambiguity
   (`ComputeHash_DistinguishesFieldsWithSharedDelimiterAmbiguity`) proved that
   `EntryType="a\nb", Payload="c"` and `EntryType="a", Payload="b\nc"` both serialize to the
   identical joined string and therefore the identical SHA-256 hash — a genuine collision that
   would let a tampered entry with content rearranged across the `EntryType`/`Payload` boundary
   pass tamper-evidence verification undetected. Fixed by switching to netstring-style
   length-prefixed field encoding (`{utf8ByteLength}:{value}` per field, no separator), which is
   provably unambiguous regardless of field content — a parser can always tell where one field
   ends and the next begins. Reconfirmed via the full Domain test suite (217/217 passing) after
   the fix.
2. **SQLite cannot translate `ORDER BY` on `DateTimeOffset` server-side.**
   `StartupMarkerRepository.GetMostRecentAsync` originally ordered by `StartedAtUtc` in the LINQ
   query itself; the SQLite EF Core provider throws
   `NotSupportedException: SQLite does not support expressions of type 'DateTimeOffset' in ORDER
   BY clauses` at query-translation time. Fixed by loading the (small — one row per process start)
   `StartupMarkers` table fully and ordering client-side with LINQ-to-Objects, rather than adding
   a second surrogate sortable column purely to work around the provider limitation.
3. **SQLite connection-pool file locks blocked test cleanup on Windows.** All three
   Persistence.Tests classes failed in `Dispose()` with
   `IOException: The process cannot access the file '...' because it is being used by another
   process`, even after every `DbContext`/`SqliteConnection` the test had created was disposed.
   Root cause: `Microsoft.Data.Sqlite` pools native SQLite connections by connection string,
   keeping the underlying OS file handle open in a background pool independent of the wrapper
   objects' disposal. Fixed by calling `Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools()` at
   the start of each test class's `Dispose()`, before `File.Delete(...)`.

A fourth issue, found the same way, was in the *new* code written to fix bug 3's test coverage:
`SqliteBackupService.VerifyBackupIntegrityAsync` originally assumed `PRAGMA integrity_check`
always returns a result string, even for a file that isn't a SQLite database at all. In practice,
`PRAGMA integrity_check` against non-SQLite bytes throws `SqliteException` ("file is not a
database") rather than returning a bad-but-present string. Fixed by wrapping the pragma in a
`try/catch (SqliteException)` and reporting that as an invalid backup with the underlying SQLite
error message, rather than letting the exception propagate out of a method whose entire contract
is "tell me whether this backup is trustworthy".

## Consequences

- `TradingBot.Persistence` is a new project with its own EF Core migrations
  (`Migrations/20260711181125_InitialCreate.*`), generated via `dotnet-ef migrations add
  InitialCreate` and applied at Service startup via `Database.MigrateAsync()` in `Program.cs`
  before any hosted service starts — the database schema is never out of sync with what the code
  expects to query.
- The file-based `StartupMarkerStore` (stage 05, `TradingBot.Infrastructure.Diagnostics`) is
  deleted outright, not deprecated in place — `StartupMarkerRepository` (SQLite-backed) is now the
  only implementation of `IStartupMarkerRepository`, and `StartupMarker` gained an explicit `Id`
  (`Guid`) so the same row created at startup can be unambiguously updated at clean shutdown,
  which the file-based, single-file-per-process-run store never needed.
- `Worker.StopAsync` now appends a `BotStateTransition` audit entry on every state machine
  transition (Running → ShuttingDown → Stopped), giving STG02-12 and STG03-05's "durable audit
  persistence" a real destination for the first time — though only bot-lifecycle transitions are
  wired to it in this stage; wiring `PolicyEngine.History` and trade/order state transitions to
  the same audit log is later stage work, tracked as `Partial` in traceability until then.
- 23 new Domain tests (`AuditChainHasherTests`, `AuditEntryTests`) and 21 new Persistence
  integration tests against real SQLite temp-file databases (`AuditLogRepositoryTests`,
  `StartupMarkerRepositoryTests`, `SqliteBackupServiceTests`), plus 3 new `StartupMarkerTests`
  covering the new `Id` field. Full solution: 345 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **A single shared, injected `DbContext` singleton** — rejected: `DbContext` is documented as not
  thread-safe; two concurrently running hosted services (`Worker`, `IpcHealthHostedService`) would
  race on it the moment either touched the database.
- **`PooledDbContextFactory<T>`** — attempted first, rejected only because it could not be
  resolved by the compiler in this EF Core version despite being present in the assembly; a
  hand-written factory achieves the same per-call-context goal without depending on an ambiguous
  API surface.
- **A `SemaphoreSlim` around audit-log appends** — considered as the concurrency-safety mechanism,
  rejected in favor of the transactional read-tail-then-insert approach once the repository moved
  to `IDbContextFactory`: a transaction backed by the database's own primary-key constraint
  protects correctness even across multiple processes sharing one database file, which an
  in-process semaphore never could.
- **Raw file copy for backups** — rejected: no consistency guarantee if the live database is
  mid-write during the copy; `VACUUM INTO` is SQLite's own documented mechanism for exactly this.
