# Operational Runbook

Audience: whoever is on call for a running TradingBot deployment. Each section is a self-contained
procedure — jump to the one matching your situation.

## Emergency stop (I need trading to stop right now)

1. Open the Desktop app's **Trade Control** tab and click **Emergency Stop**, or send an
   `EmergencyStop` request on the TradeControl IPC channel with `Permission.EmergencyStop`
   (Operator role or above — no re-authentication required, since this is not a "dangerous"
   action in the platform's permission matrix; a delay to re-authenticate would defeat the
   point).
2. This latches both `BotStateMachine` and `SafetyStateMachine` to `EmergencyStopped`, attempts to
   cancel every open order and close every open position the Service currently tracks, and raises
   a `Critical` alert on every configured notification channel.
3. **This is a one-way latch.** Neither Pause/Resume nor any other Trade Control action can leave
   `EmergencyStopped` — attempting `Resume` returns a graceful failure (`"cannot transition from
   'EmergencyStopped' to 'Running'"`), it does not silently succeed or crash the connection.
4. Recovery requires a full Service restart (which reinitializes `BotStateMachine`/
   `SafetyStateMachine` to their startup states) plus a deliberate operator decision to resume
   trading — there is no "un-emergency-stop" button by design, per the platform's capital
   preservation principle. Before restarting: confirm *why* the emergency stop was triggered and
   that the underlying condition is resolved, not just that the alert has gone quiet.

## Safety state recovery (Degraded/Halted, not EmergencyStopped)

`SafetyState.Degraded` or `SafetyState.Halted` (short of `EmergencyStopped`) indicate a
circuit-breaker trip or a data-quality/risk-check failure, not necessarily an emergency. Check the
**Dashboard** tab for the specific trigger (`Domain.CircuitBreakers.SafetyTrigger`), the **Alerts**
tab for the corresponding alert, and the **Settings** tab's policy history for any recent override
that might be the cause. `SafetyState.Recovering` requires an explicit operator action — never
automatic — consistent with `SafetyStateMachine`'s own transition table
(`docs_governance/09_Operational_Safety_Policy.md`).

## Database restore / rollback

Every Service startup that finds an existing database takes a verified `VACUUM INTO` backup
(`Persistence.Backup.SqliteBackupService.BackupAsync`) under
`%LOCALAPPDATA%\TradingBot\backups\` before running migrations.

1. Stop the `TradingBot` Windows Service (`Stop-Service TradingBot` or Services.msc).
2. Identify the backup to restore — filenames are timestamped.
3. Restore via `SqliteBackupService.RestoreAsync`, which verifies the backup file before copying
   it over the live database (it refuses an unverified or corrupt backup rather than restoring
   blindly — do not bypass this by copying the file manually).
4. Restart the Service. It will re-apply any migrations the restored database is behind on.

If rolling back an **upgrade** specifically: restore the pre-upgrade database backup as above,
then reinstall the prior version's MSI (`msiexec /i TradingBot-<prior-version>.msi`, kept from the
previous release) — see [`installer/README.md`](../../installer/README.md).

## Credential rotation

1. Generate a new Binance API key/secret pair. **Never grant withdrawal permission.**
2. Stop the Service.
3. Replace the stored credential via the same configuration-import path used for initial setup
   (`Application.Configuration.ConfigurationImporter`) — the new secret is DPAPI-encrypted at
   rest by `Infrastructure.Security.DpapiSecretVault` the same way the original was.
4. Restart the Service and confirm the Dashboard tab's account-readiness check goes green before
   resuming trading.
5. Revoke the old API key from the Binance account settings once the new one is confirmed working.

## Audit-chain tamper response

`Application.Audit.AuditIntegrityMonitor` periodically re-walks the hash-chained audit log
(`Persistence.Audit.AuditLogRepository`) and raises a `Critical` alert the moment it finds a break
in the chain. If this fires:

1. **Do not restart the Service before preserving evidence** — copy the current database file
   (not a live connection) to a separate location for forensic review.
2. Treat this as a security incident, not a data-corruption bug: a broken hash chain means a
   stored audit entry was modified or deleted after the fact, which should be impossible through
   any normal code path in this platform.
3. Cross-reference the audit log against the Alerts tab's history and any external logs
   (Windows Event Log — the Service writes to the `TradingBot` event source) for the window
   around the break.
4. Do not resume live trading until the cause is understood — a compromised audit trail means you
   can no longer trust that the trading history it recorded is complete or accurate.

## Live-trading unlock revoked unexpectedly

`Application.Security.LiveTradingUnlockService`'s auto-revocation monitor revokes a
`MachineBoundUnlock` if its conditions stop holding (e.g. the machine identity no longer matches).
This is fail-safe behavior, not a bug — before re-issuing the unlock, confirm why the original
conditions stopped holding (hardware change, virtualization, moved installation) rather than
immediately re-requesting a new unlock.

## Update failed to apply

`Application.Deployment.SafeUpdateOrchestrator` refuses to proceed with an update unless all four
conditions hold: package signature verifies against a trusted signer, the package hash matches,
a fresh database backup just succeeded, and the running Windows version is still supported. Check
`SafeUpdateDecision.Reasons` (surfaced in Service logs) for which condition failed — this is
working as designed, not a defect to work around.
