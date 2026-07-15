# TradingBot

Windows-based modular Binance algorithmic trading platform. See
[`00_Master_Prompt_for_Claude_Code.md`](00_Master_Prompt_for_Claude_Code.md) for the operating
contract and [`docs_governance/`](docs_governance/) for the mandatory project standards this
codebase is built against.

**This software cannot guarantee profitability.** Live trading is disabled by default and is
gated behind the mandatory Simulation → Backtest → Walk-forward → Paper → Testnet → Live shadow
→ Manual micro-size live → Capped autonomous live progression described in
[`docs_governance/09_Operational_Safety_Policy.md`](docs_governance/09_Operational_Safety_Policy.md).

## Solution layout

```
TradingBot.slnx
Directory.Build.props        # shared MSBuild settings (nullable, analyzers, warnings-as-errors)
Directory.Packages.props     # central package management — all package versions pinned here
.editorconfig                # enforced coding standards (file-scoped namespaces, naming, etc.)
global.json                  # pinned .NET SDK version
NuGet.config                 # nuget.org only, package source mapping
build/                       # build.ps1, test.ps1, clean.ps1
docs/
  architecture/adr/          # Architecture Decision Records
  traceability/              # requirement -> implementation -> test mapping
  guides/                    # user, admin, and developer guides
  runbooks/                  # operational runbook (incident response, recovery)
  security/                  # SBOM, vulnerability scan results, security evidence summary
  KNOWN_LIMITATIONS.md
  RELEASE_CHECKLIST.md
installer/
  TradingBot.Installer/      # WiX v5 MSI project
src/
  TradingBot.Domain/         # entities, value objects, state machines — no dependencies
  TradingBot.Application/    # use cases / ports — depends on Domain only
  TradingBot.Infrastructure/ # Binance clients, credential storage — depends on Application, Domain
  TradingBot.Persistence/    # EF Core / SQLite, repositories, audit log
  TradingBot.Contracts/      # serializable DTOs for the Service <-> Desktop IPC boundary
  TradingBot.Service/        # Worker Service composition root (installable as a Windows Service)
  TradingBot.Desktop/        # WPF MVVM control plane — talks to Service only via Contracts/IPC
tests/
  TradingBot.Domain.Tests/
  TradingBot.Application.Tests/
  TradingBot.Infrastructure.Tests/
  TradingBot.Persistence.Tests/
  TradingBot.Contracts.Tests/
  TradingBot.Desktop.Tests/
  TradingBot.EndToEnd.Tests/      # multi-channel IPC scenarios against real hosted services
  TradingBot.ArchitectureTests/   # NetArchTest boundary/layering rules
```

See [ADR 0001](docs/architecture/adr/0001-clean-architecture-project-boundaries.md) for why the
projects are split this way, and [ADR 0002](docs/architecture/adr/0002-central-package-management-and-build-standards.md)
for the build/package standardization.

## Documentation

- [User guide](docs/guides/user-guide.md) — using the Desktop control plane day to day.
- [Admin guide](docs/guides/admin-guide.md) — installation, credentials, live-trading unlock.
- [Developer guide](docs/guides/developer-guide.md) — architecture, adding a strategy, testing.
- [Operational runbook](docs/runbooks/operational-runbook.md) — incident response and recovery.
- [Security evidence](docs/security/SECURITY_EVIDENCE.md) — SBOM, vulnerability scan, signing.
- [Known limitations](docs/KNOWN_LIMITATIONS.md)
- [Release checklist](docs/RELEASE_CHECKLIST.md)

## Prerequisites

- .NET 10 SDK (pinned in [`global.json`](global.json) to `10.0.301`)
- Windows (the Service, Infrastructure, Persistence, and Desktop projects target
  `net10.0-windows`)

## Build, test, clean

```powershell
./build/build.ps1              # restore + build (Release) + test
./build/build.ps1 -Configuration Debug -SkipTests
./build/test.ps1                # run the full test suite with coverage collection
./build/clean.ps1               # remove bin/, obj/, TestResults/
```

Or directly via the .NET CLI:

```powershell
dotnet restore TradingBot.slnx
dotnet build TradingBot.slnx
dotnet test TradingBot.slnx
```

## Coding standards (enforced, not just documented)

- Nullable reference types, file-scoped namespaces, and explicit access modifiers are
  build-time errors when violated (`.editorconfig` + `Directory.Build.props`).
- `TreatWarningsAsErrors` is enabled solution-wide; the full .NET analyzer suite runs on every
  build (`AnalysisLevel=latest-recommended`).
- Layering rules (Domain has no outward dependencies, Desktop never touches the trading core
  directly, etc.) are enforced by `TradingBot.ArchitectureTests`, not just code review.
- Async I/O methods must use the `Async` suffix and accept a `CancellationToken`.
- No direct system clock usage: inject `TimeProvider` rather than calling
  `DateTime.Now`/`DateTime.UtcNow` (see `TradingBot.Service.Worker` for the pattern).

## Development stages

This project is delivered as a sequence of numbered stage prompts under
[`stages/`](stages/), executed one at a time per
[`00_Master_Prompt_for_Claude_Code.md`](00_Master_Prompt_for_Claude_Code.md). Do not skip risk,
backtesting, Testnet, shadow, or live-gating stages.
