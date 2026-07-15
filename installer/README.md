# TradingBot Installer

Stage 40's signed Windows installer, built with the [WiX Toolset](https://wixtoolset.org/) v5 via
its `dotnet build`-integrated SDK — no separate WiX Toolset installation is required beyond
`dotnet restore`.

## What it does

- Installs `TradingBot.Service.exe` and its self-contained runtime under
  `%ProgramFiles%\TradingBot\Service`, registers it as the `TradingBot` Windows Service
  (`Start=auto`, runs as `LocalSystem` — see `Package.wxs`'s own comment for why), and pre-creates
  the `TradingBot` Windows Event Log source while elevated.
- Installs `TradingBot.Desktop.exe` and its self-contained runtime under
  `%ProgramFiles%\TradingBot\Desktop`, with a Start Menu shortcut.
- Supports in-place **upgrade** (a newer version's installer automatically removes the prior
  version first, guided by MSI's `MajorUpgrade` mechanism) and blocks accidental **downgrade**.
- Supports **repair** natively via `msiexec /fa` (no additional authoring needed — MSI re-installs
  any missing/corrupted file against the same component set).
- Supports **uninstall** via `msiexec /x` or "Apps & Features," which stops and removes the
  Windows Service. It deliberately does **not** delete the database, credential vault, or logs
  under `%LOCALAPPDATA%\TradingBot` — an uninstall must never be a silent way to lose trading
  history.
- Blocks installation on an unsupported Windows version (`VersionNT < 1000`, i.e. older than
  Windows 10 / Windows Server 2016) via a `Launch` condition — the same floor
  `Domain.Deployment.SupportedWindowsPolicy.Default` enforces a second time at Service startup.

**Rollback** and the **safe update workflow** are primarily handled at the application layer, not
inside the MSI itself: `Domain.Deployment.SafeUpdateEvaluator` (pure decision logic) and
`Application.Deployment.SafeUpdateOrchestrator` (fetches live evidence — package signature
verification, a fresh pre-update database backup via `Persistence.Backup.SqliteBackupService`, and
the current Windows version) together decide whether an update may proceed at all, and
`Service.Program.cs` now takes a verified pre-migration database backup automatically before
every startup that finds an existing database. If an upgrade needs to be rolled back, restore the
database from the timestamped backup under `%LOCALAPPDATA%\TradingBot\backups\` via
`SqliteBackupService.RestoreAsync`, then reinstall the prior version's MSI (kept from the previous
release) with `msiexec /i TradingBot-<prior-version>.msi`.

## Building

```powershell
.\build\build-installer.ps1 -Version 1.0.0.0
```

This publishes both `TradingBot.Service` and `TradingBot.Desktop` self-contained for `win-x64`
into `installer\TradingBot.Installer\publish\{service,desktop}`, then builds the MSI. See
`build/build-installer.ps1` for the exact steps, and `build/New-DevCodeSigningCertificate.ps1` for
generating a local, non-production code-signing certificate to sign the resulting MSI with
(**development/test only** — see that script's own doc comment for what a production release
needs instead).

`installer/TradingBot.Installer` is deliberately **not** part of `TradingBot.slnx` — the main
solution's `dotnet build`/`dotnet test` (this codebase's continuously-verified quality gate) stays
unaffected by installer packaging, the same way `build/generate-sbom.ps1`/
`build/scan-vulnerabilities.ps1` are separate utility scripts outside the main test run.
