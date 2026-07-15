# Developer Guide

Audience: an engineer extending or maintaining this codebase. Start with
[`00_Master_Prompt_for_Claude_Code.md`](../../00_Master_Prompt_for_Claude_Code.md) (the operating
contract) and [`docs_governance/`](../../docs_governance/) (mandatory standards) — this guide
assumes both and does not repeat them.

## Architecture at a glance

Clean architecture, strict inward dependency direction, enforced at build time by
`TradingBot.ArchitectureTests` (NetArchTest), not just code review:

```
TradingBot.Domain          entities, value objects, state machines — zero dependencies
TradingBot.Application     use cases / ports — depends on Domain only
TradingBot.Infrastructure  Binance clients, credential storage — depends on Application, Domain
TradingBot.Persistence     EF Core / SQLite, repositories, audit log
TradingBot.Contracts       serializable DTOs for the Service <-> Desktop IPC boundary
TradingBot.Service         Worker Service composition root (installable as a Windows Service)
TradingBot.Desktop         WPF MVVM control plane — talks to Service only via Contracts/IPC
```

See [ADR 0001](../architecture/adr/0001-clean-architecture-project-boundaries.md) for the full
rationale, and every other ADR under `docs/architecture/adr/` for the decision behind each stage's
design (41+ ADRs, one or more per stage, each covering context/decision/consequences/alternatives).

### The IPC pattern

The Service and Desktop never share memory or a database connection directly — every interaction
crosses a named pipe, ACL'd to the current Windows user, framed as length-prefixed JSON
(`Contracts.Ipc.IpcFraming`). Every channel (Health, Dashboard, Policy, Chart, TradeControl,
Alerts, LiveGating) follows the same shape: one `*Request` record with an `Operation` string
discriminator, one `*Response` record, a `*IpcServer`/`*IpcClient` pair, and one
`Ipc*HostedService` (a plain `BackgroundService` subclass in `TradingBot.Service`) that
constructs the server and routes each operation to the relevant Application-layer service. Adding
a new channel means adding these same five pieces — copy the shape of an existing channel (e.g.
`Policy`, the simplest one) rather than inventing a new transport pattern.

### State machines

`Domain.Primitives.StateMachineEntity<TState>` is the base for every safety-relevant state
machine (`BotStateMachine`, `SafetyStateMachine`, `Order`, `TradeIntent`, ...). Each declares its
own allowed-transitions table; an illegal transition throws
`Domain.Primitives.InvalidStateTransitionException` (a `DomainException`) rather than silently
no-op'ing. **Any code calling into a state machine from an IPC handler must catch
`DomainException`**, not just `InvalidOperationException`/`KeyNotFoundException` — a real defect
of exactly this shape was found and fixed during stage 41's end-to-end testing (see ADR 0042 and
`tests/TradingBot.EndToEnd.Tests`): `IpcTradeControlHostedService` didn't catch
`InvalidStateTransitionException`, so calling `Resume` after an `EmergencyStop` crashed the IPC
connection instead of returning a graceful failure.

## Adding a strategy

Implement `Domain.Strategies.IStrategy`:

```csharp
public interface IStrategy
{
    StrategyManifest Manifest { get; }
    IReadOnlyList<TradeIntent> Evaluate(StrategyContext context);
}
```

Non-negotiable constraints, enforced by the interface's own shape and by
`TradingBot.ArchitectureTests`:

- `Evaluate` must be deterministic and side-effect-free — no I/O, no mutable static state, no
  Binance calls. The same `StrategyContext` must always produce the same `TradeIntent` list.
- A strategy **only ever proposes** `TradeIntent` objects — it never places an order, never calls
  a gateway client, and never sees risk-engine or position-sizing internals. Every intent a
  strategy returns still has to pass `Risk.PreTradeRiskEngine`'s twelve checks and
  `Sizing.PositionSizingEngine` before anything reaches the exchange.
- Ship a `StrategyManifest` (`Domain.Strategies.StrategyManifest`) declaring the strategy's
  parameters (`StrategyParameterDefinition`), and sign it (`StrategyManifestSigner`) — an
  unsigned or untrusted-signer manifest is refused by `StrategyManifestVerifier` at load time
  (see [security evidence](../security/SECURITY_EVIDENCE.md)).

Look at `Domain.Strategies.TrendFollowing`/`RangeMeanReversion`/`BreakoutMomentum`/`Scalping`/
`DollarCostAveraging` for five working examples spanning directional, mean-reversion, breakout,
order-book-aware, and planned-execution styles.

## Testing

```powershell
dotnet build TradingBot.slnx
dotnet test TradingBot.slnx
```

Every stage in this project's history has kept the full suite green with 0 warnings/0 errors
(currently 2,072+ tests across Domain, Application, Infrastructure, Persistence, Contracts,
Desktop, EndToEnd, and ArchitectureTests). `docs_governance/06_Test_Strategy.md` defines the
required coverage shape per unit: normal, boundary, failure, concurrency, and recovery cases —
apply the same shape to new code, not just the happy path.

`tests/TradingBot.EndToEnd.Tests` is the newest test project (stage 41): it constructs the real
`Ipc*HostedService` classes directly — the same classes the Service process hosts — against a
real Application-layer service graph, and drives genuine named-pipe client/server scenarios
spanning multiple channels in one test. Use this project's shape
(`EndToEndServiceFixture`/`OperatorScenarioTests`) as the template for any future cross-channel
scenario, rather than adding ad hoc integration tests to a single-channel test project.

## Adding a build-time check or script

`build/*.ps1` scripts (`build.ps1`, `test.ps1`, `clean.ps1`, `generate-sbom.ps1`,
`scan-vulnerabilities.ps1`, `build-installer.ps1`) are intentionally thin wrappers around
already-unit-tested Domain/Infrastructure logic — put real logic in a tested class, not in the
script. **Avoid non-ASCII punctuation (em dashes, smart quotes) inside active PowerShell string
literals** — a script without a UTF-8 BOM parses under the host's default ANSI code page on
Windows PowerShell 5.1, and a multi-byte UTF-8 character inside a string literal can break the
string's terminator and fail the whole script. This is not a hypothetical: it happened in
`scan-vulnerabilities.ps1` and was only caught when the script was finally executed for real in
stage 41 (see [security evidence](../security/SECURITY_EVIDENCE.md)). Comments are unaffected —
garbled text in a comment is harmless.

## Where to look next

- [`docs/architecture/adr/`](../architecture/adr/) — one or more ADRs per stage, in order; read
  sequentially for the platform's full design history.
- [`docs/traceability/requirements_traceability.md`](../traceability/requirements_traceability.md)
  — every requirement mapped to its implementation and test.
- [`CHANGELOG.md`](../../CHANGELOG.md) — one section per stage.
- [`docs/KNOWN_LIMITATIONS.md`](../KNOWN_LIMITATIONS.md) — gaps to be aware of before building on
  top of a given area.
