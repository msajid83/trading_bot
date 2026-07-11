# ADR 0001: Clean Architecture Project Boundaries

## Status

Accepted

## Context

docs_governance/03_Architecture_Principles.md mandates clean architecture, dependency
inversion, a centralized risk authority, and an explicit separation between the Windows
Service runtime and the WPF control plane. The solution needs project boundaries that make
these rules structurally enforceable rather than merely documented.

## Decision

The solution is split into the following projects, with dependencies flowing in one direction
only (innermost to outermost):

| Project | Role | May depend on |
|---|---|---|
| `TradingBot.Domain` | Entities, value objects, state machines. No framework dependencies. | (none) |
| `TradingBot.Application` | Use cases, interfaces (ports) implemented by outer layers. | `Domain` |
| `TradingBot.Infrastructure` | Binance REST/WebSocket clients, credential storage, external adapters. | `Application`, `Domain` |
| `TradingBot.Persistence` | EF Core, SQLite, repositories, migrations, audit log. | `Application`, `Domain` |
| `TradingBot.Contracts` | Serializable DTOs for the Service <-> Desktop IPC boundary. No dependencies on any other project. | (none) |
| `TradingBot.Service` | .NET Worker Service composition root; hosts the trading runtime headlessly as a Windows Service. | `Application`, `Infrastructure`, `Persistence`, `Contracts`, `Domain` |
| `TradingBot.Desktop` | WPF MVVM control plane. Talks to `TradingBot.Service` only through `TradingBot.Contracts` over IPC. | `Contracts` only |

Each `src` project has a matching test project (`TradingBot.<Name>.Tests`), plus a dedicated
`TradingBot.ArchitectureTests` project that uses NetArchTest.Rules to assert these dependency
rules at build/test time rather than relying on code review alone.

## Consequences

- `TradingBot.Desktop` cannot reference `TradingBot.Domain`/`Application`/`Infrastructure`/
  `Persistence` even transitively — enforced by `LayeringRulesTests.Desktop_ShouldNotDependOnTradingCoreDirectly`.
  This means all UI functionality (stage 31+) must be built against the IPC contract surface,
  which keeps the WPF process free of trading logic and lets the Windows Service keep running
  (and trading, subject to the risk engine) with no desktop process attached.
- `TradingBot.Domain` and `TradingBot.Application` target plain `net10.0` (no OS dependency),
  keeping the core logic portable and fast to unit test. `TradingBot.Infrastructure`,
  `TradingBot.Persistence`, `TradingBot.Service`, and `TradingBot.Desktop` target
  `net10.0-windows` because they will need DPAPI / Windows Credential Manager (stage 04) and
  WPF (Desktop only).
- Adding a new outward dependency (e.g. Domain referencing Infrastructure) now fails a test,
  not just a code review comment.

## Alternatives Considered

- **Single project with folders** — rejected: nothing stops a future stage from accidentally
  wiring a strategy directly to a Binance client, which would violate the non-negotiable rule
  that "strategies generate TradeIntent objects only; they never call Binance."
- **Enforcing boundaries only via code review** — rejected: docs_governance/02_Definition_of_Done.md
  requires a build/test gate, not a process gate, for architectural invariants.
