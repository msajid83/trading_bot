# Requirements Traceability

Template source: [`docs_governance/10_Requirements_Traceability_Template.md`](../../docs_governance/10_Requirements_Traceability_Template.md).

| Requirement ID | Requirement | Source | Implementation | Test | Status | Notes |
|---|---|---|---|---|---|---|
| STG01-01 | Create the .NET 10 solution and project boundaries | stages/01_Repository_and_Solution_Scaffolding.md | `TradingBot.slnx`, `src/*` | Manual build verification | Done | 12 projects, clean-architecture layering |
| STG01-02 | Central package management | stages/01_Repository_and_Solution_Scaffolding.md | `Directory.Packages.props` | `dotnet restore` succeeds | Done | All `PackageReference` entries version-free |
| STG01-03 | Analyzers / static analysis enforced | stages/01_Repository_and_Solution_Scaffolding.md, docs_governance/04_Coding_Standards.md | `Directory.Build.props` (`TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`) | `dotnet build` (0 warnings, 0 errors) | Done | |
| STG01-04 | Build scripts | stages/01_Repository_and_Solution_Scaffolding.md | `build/build.ps1`, `build/test.ps1`, `build/clean.ps1` | Manual execution (`./build/build.ps1`) | Done | Ran end-to-end during this stage |
| STG01-05 | Folder conventions | stages/01_Repository_and_Solution_Scaffolding.md | `src/`, `tests/`, `docs/architecture/adr/`, `docs/traceability/` | N/A (structural) | Done | Documented in README.md |
| STG01-06 | Baseline README and architecture skeleton | stages/01_Repository_and_Solution_Scaffolding.md | `README.md`, ADR 0001, ADR 0002 | N/A | Done | |
| STG01-07 | No Binance or trading behavior | stages/01_Repository_and_Solution_Scaffolding.md | (absence of such code) | Manual code review | Done | Only scaffolding/marker types and a heartbeat `Worker` exist |
| STG01-08 | Clean architecture / dependency inversion boundaries | docs_governance/03_Architecture_Principles.md | Project reference graph (ADR 0001) | `TradingBot.ArchitectureTests.LayeringRulesTests` (7 tests) | Done | Enforced at test time, not just review |
| STG01-09 | Separation of Windows Service runtime and WPF control plane | docs_governance/03_Architecture_Principles.md | `TradingBot.Desktop` references only `TradingBot.Contracts` | `Desktop_ShouldNotDependOnTradingCoreDirectly` | Done | |
| STG01-10 | Decimal for financial values / UTC internally / no direct system clock usage | docs_governance/04_Coding_Standards.md, 00_Master_Prompt_for_Claude_Code.md | `TradingBot.Service.Worker` uses injected `TimeProvider` | Build succeeds with `TreatWarningsAsErrors` | Done | No financial values exist yet in this stage; clock rule already honored for the one runtime component present |
| STG01-11 | Async suffix / CancellationToken for I/O | docs_governance/04_Coding_Standards.md | `.editorconfig` naming rule (`dotnet_naming_rule.async_methods_end_in_async`); `Worker.ExecuteAsync` propagates `CancellationToken` | Build-time enforcement (rule is `severity = error`) | Partial | Naming rule is configured and already exercised by `Worker.ExecuteAsync`/`Task.Delay`, but no real async I/O exists yet in this stage to prove CancellationToken propagation under load; full validation follows once Stage 08+ adds network I/O |
| STG01-12 | Pinned dependencies (supply chain) | docs_governance/05_Security_Standards.md | `NuGet.config` (nuget.org only, package source mapping), `Directory.Packages.props` | `dotnet restore` succeeds | Partial | Signature *validation* is `accept`, not `require`; full trusted-signer pinning deferred to stage 35 (see ADR 0002) |
