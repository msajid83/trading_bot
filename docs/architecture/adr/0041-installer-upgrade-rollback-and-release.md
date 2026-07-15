# ADR 0041: Installer, Upgrade, Rollback, and Release

## Status

Accepted

## Context

Stage 40's objective — "Create signed installer, service registration, upgrade/repair/uninstall/
rollback, safe update workflow and supported-Windows validation" — is the first stage in this
session whose deliverable is primarily packaging/deployment tooling rather than C# domain logic.
The master prompt's technology baseline names "signed Windows installer" explicitly; no installer
infrastructure (WiX, MSIX, ClickOnce, Inno Setup, or otherwise) existed anywhere in the repository
before this stage.

Two prerequisites already existed from earlier stages and needed to be reused, not reinvented:
`Domain.Updates.UpdatePackageManifest`/`UpdatePackageSigner`/`UpdatePackageVerifier` (stage 35) —
an ECDSA/SHA-256 signed declaration of a version, release notes, and package hash, verified
against `Security.TrustedSignerRegistry` — and `Persistence.Backup.SqliteBackupService` (stage 07)
— `VACUUM INTO`-based backup plus independently-verified restore-readiness, which existed but had
never been called automatically by anything before a database migration ran.

## Decision

### The installer is a real, buildable WiX v5 MSI — not a stub or a design document

`installer/TradingBot.Installer` is a genuine `WixToolset.Sdk`-based project, built with `dotnet
build` (no separate WiX Toolset installation required beyond `dotnet restore`), and was verified
end-to-end in this environment: `build-installer.ps1` was run for real, producing an actual signed
454 KB `.msi` plus ~88 MB of cabinet content containing the real self-contained
`TradingBot.Service.exe`/`TradingBot.Desktop.exe` publish output. Two build-environment issues
were found and fixed during that verification, not left as unverified guesses: embedding the
cabinet (`MediaTemplate EmbedCab="yes"`) triggered a WiX-internal long-path drive-substitution
failure against this large a payload, resolved by using external cabinets instead; and ICE60
(a validation rule assuming every shipped file without an explicit language is a font or companion
file) false-positives against .NET's own self-contained-publish satellite culture-resource DLLs,
resolved by suppressing that one ICE — both are documented inline in `Package.wxs`/
`TradingBot.Installer.wixproj` with the reasoning, not silently worked around.

### Windows Service runs as `LocalSystem`, not the installing user

`Infrastructure.Security.DpapiSecretVault` encrypts every stored credential with
`DataProtectionScope.CurrentUser` (stage 05). A Windows Service traditionally runs as `LocalSystem`
or a dedicated service account, not the interactively logged-in user — raising a real question
investigated before writing the installer: would `CurrentUser` DPAPI scope break across a service
restart, or if the Service ran as a different identity than the Desktop app? The answer is no
architecture change is needed: `LocalSystem` is a fixed, stable identity present on every Windows
installation with its own persistent profile (unlike "whoever happens to be logged in"), and the
Desktop app never touches the vault directly — it only talks to the Service over the existing named
pipe IPC channel (stage 06). `DataProtectionScope.CurrentUser` under the Service's own fixed
`LocalSystem` identity is exactly as stable as under any single dedicated account, without this
installer needing to capture and persist a logon password (a materially larger attack surface for
a credential vault this platform already goes to considerable lengths to protect).

### Upgrade/repair/uninstall are native MSI mechanics; rollback and the safe update workflow are application-layer

MSI's own `MajorUpgrade` element (with `Schedule="afterInstallInitialize"`) handles in-place
upgrade and blocks accidental downgrade natively — no custom authoring needed. Repair
(`msiexec /fa`) and uninstall (`msiexec /x`) are equally native to the same component/GUID
declarations already present for install. Uninstall deliberately does **not** delete the database,
credential vault, or logs under `%LOCALAPPDATA%\TradingBot` — an uninstall silently destroying
trading history would be exactly the kind of data-loss footgun this platform's "capital
preservation over trade frequency" principle warns against.

"Rollback" and "safe update workflow," by contrast, are genuinely new domain logic, not something
MSI provides out of the box: `Domain.Deployment.SafeUpdateEvaluator` (pure, four-condition
decision: package signature verified, database backup succeeded, Windows version still supported,
candidate version not an unintended downgrade) and `Application.Deployment.SafeUpdateOrchestrator`
(fetches the live evidence those four conditions need and combines them) mirror
`LiveGating.RolloutReadinessService`'s "orchestrate the pure Domain evaluator, never re-implement
its logic" pattern. `Application.Deployment.IDatabaseBackupPort` is a narrow port (Application may
only depend on Domain, so the concrete `SqliteBackupService`-backed implementation,
`SqliteBackupDatabasePort`, lives in `TradingBot.Persistence`, which already references
Application) — this is the same ports-and-adapters shape every exchange/account/futures client in
this codebase already uses.

### `Service/Program.cs` now backs up an existing database before every migration, not just on request

The pre-stage-40 startup path called `Database.MigrateAsync()` unconditionally with no backup
step beforehand — `SqliteBackupService` existed and was fully capable, but nothing invoked it
automatically. This stage closes that gap directly: if `PersistenceOptions.DatabasePath` already
exists (an upgrade, not a first-ever install — a fresh install has nothing worth backing up),
`Program.cs` now takes a verified backup before migrating. `Service.Program` also now validates
the running Windows version against `Domain.Deployment.SupportedWindowsPolicy.Default` at startup
and refuses to start on an unsupported OS — defense-in-depth alongside the installer's own
`Launch` condition, since files copied onto an unsupported machine by hand bypass the installer
entirely.

### `installer/TradingBot.Installer` is deliberately not part of `TradingBot.slnx`

This codebase's `dotnet build`/`dotnet test` against `TradingBot.slnx` is the continuously-verified
quality gate every prior stage in this session has kept green. Installer packaging (self-contained
publish, WiX build, code signing) is a separate concern with a separate build script
(`build-installer.ps1`), the same way `build/generate-sbom.ps1`/`build/scan-vulnerabilities.ps1`
are utility scripts outside the main test run rather than solution projects.

## Consequences

- New `Domain.Deployment`: `WindowsVersionInfo`, `SupportedWindowsPolicy`,
  `WindowsSupportValidationResult`, `WindowsSupportValidator`, `SafeUpdateDecision`,
  `SafeUpdateEvaluator`.
- New `Application.Deployment`: `IDatabaseBackupPort`, `SafeUpdateOrchestrator`.
- New `Persistence.Backup.SqliteBackupDatabasePort` (implements `IDatabaseBackupPort`);
  `SqliteBackupService` gains `RestoreAsync` (verify-then-copy, refusing an unverified or corrupt
  backup).
- `Service/Program.cs`: takes a verified pre-migration backup when an existing database is found;
  validates `Environment.OSVersion` against `SupportedWindowsPolicy.Default` at startup and exits
  if unsupported; registers `IDatabaseBackupPort`/`SafeUpdateOrchestrator`/`SupportedWindowsPolicy`
  in DI (no automatic caller yet — the installer's own custom action, or a future update-checker
  stage, is the intended caller).
- New `installer/TradingBot.Installer` (WiX v5 MSI project, verified to build a real signed
  installer end-to-end in this environment), `installer/README.md`, `installer/.gitignore`.
- New `build/build-installer.ps1` (publish + package + optional sign) and
  `build/New-DevCodeSigningCertificate.ps1` (local development/test-only self-signed certificate
  generator — a production release needs a CA-issued certificate instead, documented explicitly in
  that script's own doc comment, the same "documented known limitation, not silently accepted"
  posture ADR 0036 already established for `NuGet.config`'s `signatureValidationMode`).
- Two real bugs were found and fixed during end-to-end script verification, not left latent:
  `build-installer.ps1` was missing `-c $Configuration` on the installer's own `dotnet build`
  call (defaulting to Debug output while the script assumed Release), and `Get-PfxCertificate`'s
  `-Password` parameter does not exist in Windows PowerShell 5.1 (only PowerShell 6+) — replaced
  with direct `X509Certificate2` construction, which works identically on both.
- 41 new tests across Domain (29: `WindowsVersionInfo`/`WindowsSupportValidator`/
  `SupportedWindowsPolicy`/`SafeUpdateEvaluator`), Application (6: `SafeUpdateOrchestrator`), and
  Persistence (6: four new `SqliteBackupService.RestoreAsync` cases plus two
  `SqliteBackupDatabasePort` cases) covering normal/boundary/failure/concurrency/recovery paths.
  Full solution: 2,064 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests`
  unchanged at 9 tests.

## Alternatives Considered

- **Running the Windows Service as a dedicated named service account, or as the installing user**
  — rejected: `LocalSystem` already provides everything `DataProtectionScope.CurrentUser` needs
  (a fixed, stable, always-present identity) without requiring this installer to capture and store
  a logon password, and the Desktop app's own credential access is already fully mediated through
  the Service via named-pipe IPC, so there is no cross-process DPAPI identity mismatch to solve in
  the first place.
- **Embedding the installer's cabinet (`EmbedCab="yes"`) for a single-file MSI** — rejected after
  it reproducibly triggered a WiX-internal long-path failure against this payload's real size in
  this build environment; external cabinets (shipped alongside the `.msi`) build reliably and are
  a completely standard, supported WiX distribution shape.
- **Hand-enumerating every file in the self-contained publish output as explicit WiX `<File>`
  elements** — rejected: a self-contained .NET publish produces hundreds of runtime/dependency
  files; WiX v5's directory-glob `<Files Include="...">` harvesting (verified working in this
  environment) is exactly the intended tool for this, reserving explicit `<Component>`/`<File>`
  authoring for the one file (`TradingBot.Service.exe`) that needs extra elements
  (`ServiceInstall`/`ServiceControl`) a harvested file cannot carry.
- **A custom, hand-rolled rollback/update mechanism independent of MSI** — rejected: MSI's native
  upgrade/repair/uninstall mechanics already correctly handle the file/registry-state half of
  "rollback"; only the application-data half (verifying a package's signature and taking a
  provably-restorable database backup before an update proceeds) was genuinely missing, and that
  is exactly the scope `SafeUpdateEvaluator`/`SafeUpdateOrchestrator` were built for — reusing
  MSI's own mechanics rather than duplicating them.
