# ADR 0042: Final End-to-End Validation and Handover

## Status

Accepted

## Context

Stage 41 — the final stage of the 41-stage delivery plan — asks for something none of the prior
40 stages have: "Execute end-to-end scenarios and complete user/admin/developer guides, runbooks,
traceability, security evidence, limitations and release checklist." Unlike every prior stage,
there is no new Domain/Application feature to design; the deliverable is validation and handover
documentation. `docs_governance/*.md` names no specific format for any of "runbook," "user guide,"
"admin guide," "developer guide," "release checklist," "known limitation," or "security
evidence" — only the generic traceability table header and the master prompt's 14-point stage
completion report are pre-specified. Every document's structure in this stage was designed here,
not dictated by governance.

Two things in this codebase had never actually been exercised before this stage, despite being
fully built and unit-tested: `build/generate-sbom.ps1`/`build/scan-vulnerabilities.ps1` (built in
stage 35, never run), and any test spanning more than one IPC channel in a single scenario (every
`*IpcClientServerTests.cs` file tests exactly one channel in isolation).

## Decision

### A new end-to-end test project drives real hosted services directly, not a reimplementation

`tests/TradingBot.EndToEnd.Tests` constructs `Service.IpcPolicyHostedService` and
`Service.IpcTradeControlHostedService` — the exact `BackgroundService` subclasses the real Service
process hosts — directly, with a real Application-layer service graph
(`PolicyEngine`/`PolicySettingsService`, `TradeControlService`/`AuthorizationService`/
`OwnerReauthenticationService`/`UserDirectory`/`TradeApprovalQueue`, real `BotStateMachine`/
`SafetyStateMachine`), and drives them over real named pipes with the real
`PolicyIpcClient`/`TradeControlIpcClient`. Nothing about routing, authorization, or state-machine
logic is reimplemented for the test — every assertion observes the actual wire response the real
Service process would send back for the same request. This was chosen over standing up the full
`Host.CreateApplicationBuilder` from `Service/Program.cs`, which would have pulled in Binance
connectivity, EF Core migrations, and Serilog sinks unrelated to what an IPC-channel scenario
test needs to prove.

Neither `IpcPolicyHostedService` nor `IpcTradeControlHostedService` accepts a pipe-name override —
each constructs its `PolicyIpcServer`/`TradeControlIpcServer` with the same fixed
`Contracts.Ipc.IpcPipeNames` constant the real Service process binds. Rather than changing
production code to add a test-only override, the test assembly declares
`[assembly: CollectionBehavior(DisableTestParallelization = true)]` so scenarios run sequentially
against one shared-per-test fixture — matching production's own "exactly one Service process per
machine" shape rather than working around it.

`OrderExecutionCoordinator` is wired with a gateway client that always throws
(`ThrowingOrderGatewayClient`) rather than a working fake: every scenario in this suite is
pause/resume/emergency-stop/reauth, none of which reach the gateway for an empty open-orders/
open-positions list (see `IpcTradeControlHostedService`'s own doc comment on that gap). A working
fake would be untested dead code; a throwing one fails loudly if that assumption ever stops
holding.

### Two channels, not seven — chosen for a genuine cross-channel scenario, not exhaustive coverage

The suite covers Policy and TradeControl, not all seven IPC channels. These two together were
sufficient to drive one genuine multi-channel operator scenario end-to-end (apply a policy
override on one channel, observe it reflected; trigger an emergency stop on the other channel;
confirm the resulting `BotState`/`SafetyState` and that the Policy channel remains independently
queryable afterward) without requiring `DashboardSnapshotService`'s Binance-client dependencies
(`IAccountClient`, `IKlineHistoryClient`) in the test fixture. This is a documented scope
boundary (see `docs/KNOWN_LIMITATIONS.md`), not an oversight — the `EndToEndServiceFixture`
pattern this stage established extends directly to the remaining channels if a future stage wants
that coverage.

### End-to-end testing surfaced and fixed a real defect, not a hypothetical one

Running the cross-channel emergency-stop scenario for real (not a unit test with mocked
dependencies) found that `IpcTradeControlHostedService.HandleRequestAsync`'s catch clause caught
only `InvalidOperationException`/`KeyNotFoundException`. `BotStateMachine.Resume`/`Pause`, called
from `EmergencyStopped`, throw `Domain.Primitives.InvalidStateTransitionException` — a
`DomainException`, not an `InvalidOperationException`. Attempting `Resume` after an emergency stop
therefore crashed the IPC connection (`EndOfStreamException` on the client) instead of returning a
graceful `TradeControlResponse { Success = false }`. Fixed by widening the catch clause to
`InvalidOperationException or KeyNotFoundException or DomainException` — the same "expected,
actionable input error, not a crash" posture this class already applies to every other operation.
This is exactly the class of gap end-to-end testing exists to find: a real defect at the boundary
between two components (a state machine's exception type and an IPC handler's catch clause) that
no single component's unit tests would have caught, since each component's own tests never
exercise the other's exception-handling assumptions.

### Security evidence is generated for real, not described

`build/generate-sbom.ps1` and `build/scan-vulnerabilities.ps1` were both executed for real in this
environment for the first time, producing genuine artifacts committed under `docs/security/`
(`sbom.json`, a dated vulnerability-scan output file) rather than a document merely describing
what running them *would* produce. Running `scan-vulnerabilities.ps1` for real found a second
real bug: the script's source contained an em dash (`—`) inside an active PowerShell string
literal. Without a UTF-8 BOM, Windows PowerShell 5.1 reads a `.ps1` file using the system's ANSI
code page; the multi-byte UTF-8 em dash does not round-trip through that code page as a value
that closes the string, breaking the parser outright. `generate-sbom.ps1` has an em dash too, but
inside a comment block, where corrupted bytes are harmless — which is exactly why this script had
run cleanly moments earlier while `scan-vulnerabilities.ps1` failed, and why the fix is "avoid
non-ASCII punctuation in active string literals," not "always add a BOM."

### Documentation structure

- `docs/guides/{user,admin,developer}-guide.md` — product-facing (not development-package-facing;
  `README_START_HERE.md` already covers "how to use the Claude Code stage-prompt package," a
  different audience entirely).
- `docs/runbooks/operational-runbook.md` — incident-response procedures, one section per scenario,
  each naming the exact class/method that backs it rather than describing behavior in the
  abstract.
- `docs/KNOWN_LIMITATIONS.md` — consolidates limitations already documented piecemeal across 41+
  ADRs and doc comments into one place, verified against the current codebase state (grepped for
  "in-memory"/"unavailable" rather than transcribed from memory) rather than merely aggregated.
- `docs/RELEASE_CHECKLIST.md` — each item names the command or artifact that proves it.
- `README.md`'s "Solution layout" tree corrected: it was missing `TradingBot.Contracts.Tests/` and
  `TradingBot.Desktop.Tests/` (both existed since stages 05/06/31 but were never added to the
  tree), and now lists the new `TradingBot.EndToEnd.Tests/`, `docs/guides/`, `docs/runbooks/`,
  `docs/security/`, `installer/`, `docs/KNOWN_LIMITATIONS.md`, and `docs/RELEASE_CHECKLIST.md`.

## Consequences

- New `tests/TradingBot.EndToEnd.Tests`: `EndToEndServiceFixture`, `OperatorScenarioTests` (8
  tests — normal, boundary/failure, cross-channel, recovery, and concurrency cases),
  `FakeOwnerCredentialVerifier`, `RecordingNotificationChannel`, an assembly-level
  `DisableTestParallelization` declaration. Added to `TradingBot.slnx`.
- `src/TradingBot.Service/IpcTradeControlHostedService.cs`: catch clause widened to include
  `DomainException` — a real, production-affecting fix, not a test-only workaround.
- `build/scan-vulnerabilities.ps1`: em dash replaced with a plain hyphen inside the one affected
  string literal.
- New `docs/security/sbom.json`, `docs/security/vulnerability-scan-2026-07-16.txt`,
  `docs/security/SECURITY_EVIDENCE.md`.
- New `docs/guides/user-guide.md`, `docs/guides/admin-guide.md`, `docs/guides/developer-guide.md`.
- New `docs/runbooks/operational-runbook.md`, `docs/KNOWN_LIMITATIONS.md`,
  `docs/RELEASE_CHECKLIST.md`.
- `README.md`'s solution-layout tree corrected and a Documentation section added.
- Full solution: 2,072 tests passing (2,064 prior + 8 new end-to-end), 0 warnings, 0 errors;
  `TradingBot.ArchitectureTests` unchanged at 9 tests.

## Alternatives Considered

- **Standing up the full `Host.CreateApplicationBuilder` from `Service/Program.cs` for the E2E
  suite** — rejected: pulls in Binance HTTP connectivity, EF Core migrations, and Serilog sinks
  the scenario tests don't need to prove anything about, and would make the suite slower and more
  environment-sensitive (network access, a real database file) for no additional confidence in
  the IPC-routing/authorization/state-machine behavior actually under test.
- **Giving each hosted service a test-only pipe-name override to allow parallel test execution**
  — rejected: it would add a testing seam to production code for a problem
  `DisableTestParallelization` already solves without touching `Service` at all, and sequential
  execution is a truer match to "exactly one Service process per machine" than parallel
  same-process fixtures would be anyway.
- **Adding a UTF-8 BOM to `scan-vulnerabilities.ps1` instead of removing the em dash** — considered,
  but rejected as treating the symptom: `generate-sbom.ps1` also contains an em dash and runs
  fine only because that one happens to sit in a comment. Removing the non-ASCII character from
  the one place it was live (an active string literal) fixes the actual defect and matches the
  developer guide's new guidance to avoid non-ASCII punctuation in string literals generally,
  rather than relying on every future script author remembering to save with a BOM.
- **Covering all seven IPC channels in the E2E suite** — deferred, documented in
  `docs/KNOWN_LIMITATIONS.md` rather than attempted at the cost of pulling
  `DashboardSnapshotService`'s Binance-client dependencies into the test fixture; the two-channel
  cross-channel scenario already proves the pattern extends cleanly to any additional channel.
