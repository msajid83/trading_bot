# ADR 0006: Windows Service and Desktop IPC

## Status

Accepted

## Context

Stage 05 requires the Worker Service and WPF shell to become real, running processes: secure
local IPC between them, single-instance controls for both, startup recovery markers, and health
communication. Stage 01 already scaffolded both projects and established that
`TradingBot.Desktop` may reference only `TradingBot.Contracts` (ADR 0001) — this stage has to
deliver a working IPC channel within that constraint.

## Decision

### `TradingBot.Contracts` becomes the shared IPC *library*, not just DTOs

Named-pipe access control (`System.IO.Pipes.PipeSecurity`/`PipeAccessRule`) is a Windows-only
API. `TradingBot.Contracts` is retargeted from `net10.0` to `net10.0-windows` — both of its only
consumers (Service, Desktop) already target `net10.0-windows`, so this costs nothing in
practice. With that unblocked, `TradingBot.Contracts.Ipc` holds not just the wire DTOs
(`HealthStatusRequest`/`HealthStatusResponse`) but the transport itself:
`IpcFraming` (length-prefixed JSON framing), `HealthIpcClient`/`HealthIpcServer` (the actual
named-pipe client and accept-loop server), and `IHealthIpcClient` (the abstraction that lets
`MainViewModel` be unit tested without a real pipe). `TradingBot.Contracts.Process` similarly
holds `SingleInstanceGuard`, used identically by both entry points. This is a deliberate,
documented widening of ADR 0001's original "Contracts = DTOs only" framing: the alternative was
either duplicating the framing/ACL/accept-loop code in both `TradingBot.Service` and
`TradingBot.Desktop`, or letting Desktop reference `TradingBot.Infrastructure` — the latter
would break the `Desktop_ShouldNotDependOnTradingCoreDirectly` architecture test outright. None
of this code carries Domain or Application knowledge; `LayeringRulesTests` continues to pass
unchanged.

### Named pipes with an OS-enforced ACL, not an application-level credential exchange

`HealthIpcServer` restricts the pipe to the current Windows user via an explicit
`PipeAccessRule`. This is the "authenticated local IPC" requirement from
docs_governance/05_Security_Standards.md — the OS enforces who can even open the pipe handle,
so there is no separate handshake/token to design, implement, or get wrong. If the Service is
ever installed to run under a different account than the interactive Desktop user (stage 40's
installer), this ACL needs revisiting; that is explicitly out of scope here.

Getting the ACL right took two rounds of real, test-driven debugging (see "Bugs found" below):
`PipeAccessRights.ReadWrite` alone is not sufficient to open more than one instance of the same
named pipe — `PipeAccessRights.CreateNewInstance` must also be granted, and only the *first*
instance may specify a security descriptor at all.

### Health, not full command/control

The IPC surface this stage introduces is deliberately narrow: one request/response pair
answering "what is your current health". Trade control, configuration changes over IPC, and any
other command surface belongs to stage 33; building a generic multi-message dispatch system now,
before a second message type exists to prove the abstraction right, would be exactly the
"designing for hypothetical future requirements" the coding standards warn against.
`HealthStatusResponse` only reports what the Service actually tracks in this stage (process
lifecycle, uptime, startup recovery) — not placeholder fields for safety posture or operating
mode, which aren't wired into `Worker` yet.

### Startup recovery markers: detect and report, not yet reconcile

`TradingBot.Domain.Bot.StartupMarker` is a "dirty flag" written at process start and updated to
clean only on graceful shutdown — the same crash-detection pattern used by databases and
package managers. `TradingBot.Infrastructure.Diagnostics.StartupMarkerStore` persists it as JSON
under `%LOCALAPPDATA%`, following the same "domain type has no serialization attributes;
Infrastructure maps to/from a DTO" convention as the DPAPI vault (stage 04) and the
configuration importer/exporter (ADR 0004). This stage only *detects and reports* an unclean
previous shutdown (surfaced as `HealthStatusResponse.RecoveredFromUncleanShutdown`); actually
reconciling positions and orders against the exchange after one is stage 27's job — the
"restart cannot abandon unresolved exposure" principle starts with knowing it happened.

### `Worker` drives `BotStateMachine`; `IpcHealthHostedService` only reads it

`Worker.ExecuteAsync` transitions `BotStateMachine` `Initializing → Running` at start and
`→ ShuttingDown → Stopped` in `StopAsync`, then persists the clean-shutdown marker.
`IpcHealthHostedService` never mutates the state machine — it only reads `BotStateMachine.State`
(thread-safe via the base class's transition lock, ADR 0003) to answer health queries. Both are
registered as separate `IHostedService`s sharing one `BotStateMachine` singleton, so a slow or
stuck IPC connection can never block the heartbeat loop, and vice versa.

## Bugs found and fixed while building and verifying this stage

Both were caught by writing real tests against a real named pipe (not mocks) and by manually
running the Service end to end, not just unit-testing in isolation:

1. **Pipe disposed mid-handoff.** `HealthIpcServer.RunAsync` originally declared its
   `NamedPipeServerStream` with a `using` *declaration* inside the accept loop's body. Because a
   `using` declaration's scope is the rest of its enclosing block, the pipe was disposed at the
   end of every loop iteration — immediately after handing the connection to a background
   `HandleConnectionAsync` task, before that task had actually read or written anything. Fixed by
   removing the `using` and making `HandleConnectionAsync`'s own `using (pipe)` the sole owner of
   disposal.
2. **`UnauthorizedAccessException` opening a second pipe instance.** Once (1) was fixed, every
   test needing more than one connection on the same pipe name failed creating the *second*
   `NamedPipeServerStream` instance. Root cause: an explicit `PipeSecurity` granting only
   `PipeAccessRights.ReadWrite` is not enough to open an additional instance of an
   already-existing named pipe — Windows requires `PipeAccessRights.CreateNewInstance` for that,
   separately from read/write access to the open pipe. Fixed by granting
   `ReadWrite | CreateNewInstance` and having only the first instance set the ACL (later
   instances use the plain constructor and inherit it).
3. **Negative uptime.** Manually running the Service and querying health over a real pipe (not
   just unit tests) surfaced `UptimeSeconds: -0.0007727` — `IpcHealthHostedService` computed the
   process-start timestamp with `DateTimeOffset.UtcNow` directly (a "no direct system clock
   usage" violation) while computing "now" via the injected `TimeProvider`; the two clock
   sources' sub-millisecond skew could put "now" fractionally before "start". Fixed by deriving
   both timestamps from the same source — reusing `StartupMarker.StartedAtUtc` (itself captured
   via `TimeProvider` in `Program.cs`) instead of a separately-captured `DateTimeOffset.UtcNow`.

## Consequences

- `TradingBot.Contracts` now carries real logic and gets its own test project,
  `TradingBot.Contracts.Tests`, with integration tests against a real named pipe (mirroring the
  real-DPAPI integration tests from stage 04) — each test uses a unique, GUID-suffixed pipe name
  so tests never collide with each other, the same isolation pattern used for the DPAPI vault's
  temp directories and the startup marker store's temp files.
- `TradingBot.Desktop` gets its own test project, `TradingBot.Desktop.Tests`, exercising
  `ObservableObject`, `RelayCommand`, and `MainViewModel` (via a fake `IHealthIpcClient`) without
  needing to instantiate any actual WPF window.
- Manually running the built Service confirmed, end to end: single-instance rejection of a
  second launch, a correct health response over the real pipe, and — after a forced (unclean)
  kill followed by a restart — `RecoveredFromUncleanShutdown: true` in the next health response.

## Alternatives Considered

- **gRPC over named pipes / TCP loopback** — rejected: adds a code-generation toolchain and a
  substantial dependency for a single request/response message pair that raw named pipes handle
  natively via the BCL, with no new package.
- **WCF** — rejected outright: deprecated across modern .NET, not part of the coding standard's
  technology baseline.
- **A generic multi-message envelope/dispatch system now** — rejected for this stage (see
  "Health, not full command/control" above); revisit when stage 33 actually needs a second
  message type.
