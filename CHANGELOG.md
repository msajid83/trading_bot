# Changelog

All notable changes to this project are documented in this file. Format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added — Stage 02: Domain Model and State Machines

- `TradingBot.Domain.Primitives`: `Instant` (UTC-only timestamp wrapper — the domain never reads
  the system clock directly), `Guard`, `DomainException`/`InvalidStateTransitionException`,
  `StateTransitionRecord<TState>`, and the shared `StateMachineEntity<TState>` base class that
  every stateful entity below builds on (explicit per-entity transition tables, append-only
  history, lock-protected transitions).
- Value objects: `Symbol`, `Asset`, `Price`, `Quantity`, `Percentage`, `ClientOrderId` — all
  `readonly record struct`s that validate at construction (positive price/quantity, bounded
  percentage, exchange-compatible symbol/client-order-id formats).
- `Signal` + `SignalLifecycleState` (Active → Expired/Superseded/Consumed).
- `TradeIntent` + `TradeIntentState` — structurally cannot reach `Approved` except through
  `PendingRiskEvaluation`, enforcing "the risk engine is final authority for every order" at the
  type level.
- `RiskDecision` (immutable snapshot: Approved/Rejected/RequiresManualApproval) +
  `RiskRejectionReason`.
- `Order` + `OrderState`, `Fill`, `OrderOverfillException` — idempotency key
  (`ClientOrderId`), fill recording with quantity-weighted average price, and a hard overfill
  guard.
- `Position` + `PositionState` — open/increase/reduce/close/liquidate lifecycle with realized PnL.
- `SafetyStateMachine` + `SafetyState`/`SafetyTrigger`, mirroring
  `docs_governance/09_Operational_Safety_Policy.md`'s pause/halt triggers; emergency stop is
  reachable from any state and only exits via an explicit `Recovering` step.
- `BotStateMachine` + `BotOperationalState` — process lifecycle, independent from
  `SafetyStateMachine`; emergency stop only ever leads to `ShuttingDown`.
- 111 new Domain unit tests (normal, boundary, failure, concurrency, and recovery cases per
  docs_governance/06_Test_Strategy.md), including two tests
  (`OrderTests.ConcurrentFills_NeverExceedRequestedQuantity`,
  `PositionTests.ConcurrentIncreases_NeverLoseAnUpdate`) that caught and drove the fix for a real
  lost-update race in `Order.RecordFill`/`Position.Increase/Reduce/Liquidate` during development.
- ADR 0003 (domain model and explicit state machines).

Still no Binance integration or order execution — `TradeIntent`/`Order`/`Position` are pure
domain models with no exchange connectivity; strategies, the risk engine, and execution wiring
arrive in later stages.

### Added — Stage 01: Repository and Solution Scaffolding

- `.NET 10` solution (`TradingBot.slnx`) with 12 projects under clean-architecture boundaries:
  `TradingBot.Domain`, `TradingBot.Application`, `TradingBot.Infrastructure`,
  `TradingBot.Persistence`, `TradingBot.Contracts`, `TradingBot.Service` (Worker Service),
  `TradingBot.Desktop` (WPF), plus one xUnit test project per `src` project and a dedicated
  `TradingBot.ArchitectureTests` project.
- Central Package Management (`Directory.Packages.props`) and shared build settings
  (`Directory.Build.props`, `.editorconfig`, `global.json`, `NuGet.config`).
- `TradingBot.ArchitectureTests.LayeringRulesTests`: NetArchTest-based boundary tests enforcing
  the dependency-direction rules from `docs_governance/03_Architecture_Principles.md`, including
  that the WPF Desktop project cannot reference the trading core directly.
- PowerShell build scripts (`build/build.ps1`, `build/test.ps1`, `build/clean.ps1`).
- ADR 0001 (clean architecture project boundaries) and ADR 0002 (central package management and
  build standardization).
- Baseline `README.md`, `.gitignore`, and requirements traceability document.
- `TradingBot.Service.Worker` scaffolding uses an injected `TimeProvider` (not
  `DateTime.Now`/`DateTimeOffset.Now`) to comply with the "no direct system clock usage" and
  "UTC internally" coding rules from the start.

No Binance integration, trading logic, persistence schema, or UI functionality is implemented in
this stage.
