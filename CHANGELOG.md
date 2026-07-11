# Changelog

All notable changes to this project are documented in this file. Format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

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
