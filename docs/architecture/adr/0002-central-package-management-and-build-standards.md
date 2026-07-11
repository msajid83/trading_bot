# ADR 0002: Central Package Management and Build Standardization

## Status

Accepted

## Context

docs_governance/05_Security_Standards.md requires pinned dependencies and an SBOM-ready
supply chain. docs_governance/04_Coding_Standards.md requires nullable reference types,
file-scoped namespaces, explicit access modifiers, and structured logging across the whole
solution. Twelve projects duplicating these settings individually would drift over time.

## Decision

- **Central Package Management (CPM)** via `Directory.Packages.props` at the repo root.
  Every `<PackageReference>` in every `.csproj` omits `Version`; the version is resolved
  once, centrally. This is the mechanism the Security Standards document points at for
  "pinned dependencies."
- **`Directory.Build.props`** at the repo root sets `Nullable`, `ImplicitUsings`,
  `TreatWarningsAsErrors`, the full .NET analyzer suite (`AnalysisLevel=latest-recommended`),
  and XML documentation generation for all non-test projects, so every project inherits the
  coding standard instead of re-declaring it.
- **`.editorconfig`** enforces file-scoped namespaces, explicit access modifiers, mandatory
  braces, and an `Async` suffix naming rule for `async` methods as build-time errors, not
  IDE suggestions — matching docs_governance/04_Coding_Standards.md literally.
- **`global.json`** pins the .NET SDK to `10.0.301` with `rollForward: latestFeature`, so a
  developer machine with a newer preview SDK does not silently change compiler/analyzer
  behavior.
- **`NuGet.config`** restricts package sources to `nuget.org` only, with package source
  mapping (`pattern="*"` → `nuget.org`), and sets `signatureValidationMode=accept` (verifies
  signatures on signed packages without requiring a curated trusted-signer certificate list).
  Escalating to `signatureValidationMode=require` with pinned repository-signer fingerprints
  is deferred to stage 35 (Security Hardening / SBOM / Signed Plugins), where SBOM tooling and
  a certificate-rotation process are the actual objective — hardcoding a fingerprint here would
  be brittle and go stale silently.
- Solution file format is `.slnx` (the .NET 10 SDK's default `dotnet new sln` output), not the
  legacy `.sln` format.

## Consequences

- Bumping a package version (e.g. `xunit`) is a one-line change in `Directory.Packages.props`
  instead of an N-project find-and-replace.
- `TreatWarningsAsErrors=true` means every static-analysis violation blocks the build — this
  stage's `Worker.cs` was already brought into compliance (CA1848 LoggerMessage source
  generators, CA1873 guarded expensive-argument evaluation) rather than suppressed wholesale.
- Test projects suppress `CA1707` (no underscores in identifiers) because
  `Method_Scenario_Expectation` is the project's deliberate test-naming convention
  (docs_governance/04_Coding_Standards.md: "Arrange/Act/Assert tests").

## Alternatives Considered

- **Per-project `<PackageReference Version="...">`** — rejected: this is exactly what CPM
  exists to eliminate, and the Security Standards document explicitly calls for pinned
  dependencies at the solution level.
- **`signatureValidationMode=require` immediately** — rejected: without a maintained
  trusted-signer list this only produces `NU3034` restore failures for every package, and
  correctly maintaining that list is stage 35's job, not stage 01's.
