# Administrator Guide

Audience: whoever installs, configures, and owns the live-trading unlock decision for a TradingBot
deployment. See the [user guide](user-guide.md) for day-to-day Desktop operation and the
[operational runbook](../runbooks/operational-runbook.md) for incident response.

## Prerequisites

- Windows 10 (build 1000+) or Windows Server 2016 or newer — enforced both by the installer's
  `Launch` condition and by `Service/Program.cs` at every startup
  (`Domain.Deployment.SupportedWindowsPolicy.Default`); older versions refuse to install or start.
- Administrator rights, to install the Windows Service and register its Event Log source.

## Installing

1. Obtain `TradingBot-<version>.msi` and its accompanying cabinet files (built via
   `build/build-installer.ps1` — see [`installer/README.md`](../../installer/README.md) for
   building from source).
2. Run the MSI. It installs `TradingBot.Service.exe` under `%ProgramFiles%\TradingBot\Service`,
   registers it as the `TradingBot` Windows Service (`Start=auto`, runs as `LocalSystem`), and
   installs `TradingBot.Desktop.exe` under `%ProgramFiles%\TradingBot\Desktop` with a Start Menu
   shortcut.
3. On first startup, the Service applies pending EF Core migrations to a fresh SQLite database
   under `%LOCALAPPDATA%\TradingBot`. No backup step runs on a first install (there is nothing yet
   to back up) — every startup *after* that takes a verified backup before migrating.

**Upgrading**: run the newer version's MSI directly — `MajorUpgrade` handles removing the prior
version automatically and blocks accidental downgrade. **Repairing**: `msiexec /fa
TradingBot-<version>.msi`. **Uninstalling**: `msiexec /x` or "Apps & Features" — this stops and
removes the Service but deliberately leaves the database, credential vault, and logs under
`%LOCALAPPDATA%\TradingBot` in place.

## Configuring Binance API credentials

Every credential is stored via `Infrastructure.Security.DpapiSecretVault` — DPAPI-encrypted files
under `%LOCALAPPDATA%\TradingBot\secrets`, scoped to the Service's own Windows identity
(`LocalSystem`), never plaintext, never logged. There is no separate credential-entry UI in this
build; an Owner-role operator supplies Testnet/production API key and secret through the same
configuration import path `Application.Configuration.ConfigurationImporter` validates (which
rejects any file `Domain.Security.SecretPatternScanner` flags as containing a raw secret in the
wrong place — see [security evidence](../security/SECURITY_EVIDENCE.md)). Binance **withdrawal
permission must never be granted** to any API key used with this platform — the master prompt
prohibits it outright, and nothing in this codebase checks for or exercises it.

## Setting operating mode and policy

Use the Desktop app's Settings tab (see the [user guide](user-guide.md#settings-tab)), or the
Policy IPC channel directly. Every operator override is clamped to
`Domain.Configuration.SafetyCeilings` — hard-coded ceilings that no runtime configuration can
loosen — and every change is versioned with full history and rollback.

## Unlocking live trading

Live trading requires progressing through every stage of the mandatory rollout ladder
(Simulation → Backtest → Walk-forward → Paper → Testnet → Live shadow → Manual micro-size live →
Capped autonomous live). The Live Gating tab shows readiness at each stage. Reaching "Manual
micro-size live" requires:

1. `Permission.ActivateLiveMode` — Owner role plus a fresh re-authentication grant.
2. A machine-bound unlock (`Domain.Security.MachineBoundUnlock`, issued via
   `Application.Security.LiveTradingUnlockService`) — tied to this specific machine's identity
   (`Infrastructure.Security.MachineIdentityProvider`), time-limited, and auto-revoked if its
   conditions stop holding.
3. The unlock automatically applies a deliberately tiny risk profile first — 0.1% risk per trade,
   $10 max order notional — so a mistake in the very first live trades cannot lose more than a
   trivial amount. Graduating past micro-size to a larger risk profile is a separate, explicit
   operator action (`LiveTradingUnlockService.GraduateFromMicroSize`); it is never automatic.

Futures trading remains disabled until separately approved per the master prompt, regardless of
live-gating unlock status for spot trading.

## Notification channels

Configure webhook, Telegram, email, and/or WhatsApp notification channels (see the Alerts tab
and `Infrastructure.Notifications`) so critical alerts (emergency stops, circuit breaker trips,
risk breaches) reach you outside the Desktop app. Every alert is deduplicated and rate-limited
(`Domain.Alerts.AlertDeduplicator`) so a repeating condition doesn't flood your channels.

## Backups and updates

Every startup that finds an existing database takes a verified `VACUUM INTO` backup
(`Persistence.Backup.SqliteBackupService`) under `%LOCALAPPDATA%\TradingBot\backups\` before
migrating — this happens automatically, with no admin action required. Before installing an
update package through the safe-update path (`Application.Deployment.SafeUpdateOrchestrator`),
the platform verifies the package's signature against `Domain.Security.TrustedSignerRegistry`,
confirms the backup just succeeded, and confirms the running Windows version is still supported —
an update that fails any of these does not proceed. See the
[operational runbook](../runbooks/operational-runbook.md) for restoring from a backup.

## Known limitations

See [`docs/KNOWN_LIMITATIONS.md`](../KNOWN_LIMITATIONS.md) for the full list — most notably that
production releases need a CA-issued code-signing certificate (this build's installer signing is
development/test-only), and that several in-memory-only stores (policy history, trusted signer
registry, re-authentication challenges) reset on Service restart.
