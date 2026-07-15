# Changelog

All notable changes to this project are documented in this file. Format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added — Stage 41: Final End-to-End Validation and Handover

- `tests/TradingBot.EndToEnd.Tests` — the first test project spanning multiple IPC channels in one
  scenario. `EndToEndServiceFixture` constructs the real `Service.IpcPolicyHostedService`/
  `IpcTradeControlHostedService` (the exact classes the Service process hosts, not a
  reimplementation) against a real Application-layer service graph, driven over real named pipes.
  `OperatorScenarioTests` covers 8 cases: policy apply/query round trip, rollback-to-nonexistent
  failure, unknown-subject/wrong-role denial, pause/resume, owner re-authentication challenge
  (correct/incorrect secret), a cross-channel policy-override-then-emergency-stop scenario with
  recovery assertions, and concurrent policy queries.
- **Real production bug found and fixed via end-to-end testing**:
  `Service.IpcTradeControlHostedService.HandleRequestAsync`'s catch clause only caught
  `InvalidOperationException`/`KeyNotFoundException`. Calling `Resume` on the trade-control channel
  after an `EmergencyStop` throws `Domain.Primitives.InvalidStateTransitionException` (a
  `DomainException`), which was not caught — crashing the IPC connection with an
  `EndOfStreamException` on the client instead of returning a graceful failure response. Fixed by
  widening the catch clause to include `DomainException`.
- `docs/security/sbom.json` and `docs/security/vulnerability-scan-2026-07-16.txt` — `build/generate-sbom.ps1`
  and `build/scan-vulnerabilities.ps1` executed for real for the first time in this repository
  (both existed, fully tested, since stage 35, but had never actually been run). Zero known
  vulnerabilities found across all 15 projects. `docs/security/SECURITY_EVIDENCE.md` summarizes
  both artifacts alongside signing, credential-handling, and audit-tamper-evidence posture.
- **Second real bug found and fixed while running the above for real**: `build/scan-vulnerabilities.ps1`
  contained an em dash inside an active PowerShell string literal, which broke Windows PowerShell
  5.1's parser (a non-BOM `.ps1` file is read under the system ANSI code page, and the multi-byte
  UTF-8 em dash does not round-trip through it as a value that closes the string). Replaced with a
  plain hyphen.
- `docs/guides/user-guide.md`, `docs/guides/admin-guide.md`, `docs/guides/developer-guide.md` —
  product-facing guides for operators, administrators, and engineers extending the platform.
- `docs/runbooks/operational-runbook.md` — incident-response procedures: emergency stop, safety-state
  recovery, database restore/rollback, credential rotation, audit-chain tamper response, live-gating
  revocation, failed update.
- `docs/KNOWN_LIMITATIONS.md` — consolidates limitations already documented across 41+ ADRs and doc
  comments (no futures order-execution path, several in-memory-only stores, development-only
  installer signing, single-tier maintenance-margin approximation, `GetRolloutReadiness` always
  reporting unavailable) into one place, verified against current code.
- `docs/RELEASE_CHECKLIST.md` — pre-release checklist; every item names the command or artifact
  that proves it.
- `README.md`: corrected the stale "Solution layout" tree (was missing `TradingBot.Contracts.Tests/`
  and `TradingBot.Desktop.Tests/`; now also lists `TradingBot.EndToEnd.Tests/`, `docs/guides/`,
  `docs/runbooks/`, `docs/security/`, `installer/`), and added a Documentation section linking the
  new guides/runbook/checklist.
- ADR 0042 (final end-to-end validation and handover).
- Full solution: 2,072 tests passing (2,064 prior + 8 new end-to-end), 0 warnings, 0 errors;
  `TradingBot.ArchitectureTests` unchanged at 9 tests.

### Added — Stage 40: Installer, Upgrade, Rollback, and Release

- `installer/TradingBot.Installer` — a real, buildable WiX v5 MSI installer (`dotnet build`
  against the WiX Toolset SDK, no separate WiX installation needed), verified end-to-end in this
  environment: it installs `TradingBot.Service.exe`/`TradingBot.Desktop.exe` and their
  self-contained runtimes, registers the `TradingBot` Windows Service (`Start=auto`, runs as
  `LocalSystem`), pre-creates the `TradingBot` Windows Event Log source while elevated, adds a
  Start Menu shortcut, and blocks installation on an unsupported Windows version. Upgrade/repair/
  uninstall are native MSI mechanics (`MajorUpgrade`, `msiexec /fa`, `msiexec /x`); uninstall
  deliberately does not delete the database/vault/logs under `%LOCALAPPDATA%\TradingBot`.
- `Domain.Deployment.SafeUpdateEvaluator` — the objective's "safe update workflow" and "rollback":
  an update may proceed only when the package's signature verifies against
  `Security.TrustedSignerRegistry`, a pre-update database backup succeeded, the current Windows
  version still meets `SupportedWindowsPolicy`, and the candidate version is not an unintended
  downgrade. `Application.Deployment.SafeUpdateOrchestrator` fetches the live evidence those four
  conditions need (via the new `IDatabaseBackupPort`, implemented by
  `Persistence.Backup.SqliteBackupDatabasePort`) and combines them.
- `Domain.Deployment.WindowsSupportValidator`/`SupportedWindowsPolicy` — supported-Windows
  validation, checked in two places for defense-in-depth: the installer's own launch condition,
  and `Service.Program` at process startup (so files copied onto an unsupported machine by hand,
  bypassing the installer, cannot silently run).
- `Persistence.Backup.SqliteBackupService.RestoreAsync` — the other half of "rollback": restores
  the live database from a backup only after independently re-verifying that backup is both
  structurally sound and its audit chain intact, refusing to restore a corrupt or tampered backup.
- `Service/Program.cs` now takes a verified pre-migration database backup automatically whenever
  an existing database is found (an upgrade, not a first-ever install) — closing the exact gap the
  pre-stage-40 startup path left open (`SqliteBackupService` existed since stage 07 but nothing
  called it before `Database.MigrateAsync()`).
- `build/build-installer.ps1` (publishes both projects self-contained, builds the MSI, optionally
  signs it) and `build/New-DevCodeSigningCertificate.ps1` (local development/test-only self-signed
  certificate generator — a production release needs a CA-issued certificate instead, documented
  explicitly in that script's own doc comment). Both scripts were run end-to-end in this
  environment, including the signing path, and two real bugs found during that run were fixed:
  the installer build was missing `-c $Configuration` (defaulted to Debug while the script assumed
  Release), and `Get-PfxCertificate`'s `-Password` parameter does not exist in Windows PowerShell
  5.1 (replaced with direct `X509Certificate2` construction).
- `installer/TradingBot.Installer` is deliberately not part of `TradingBot.slnx` — the main
  solution's `dotnet build`/`dotnet test` (this codebase's continuously-verified quality gate)
  stays unaffected by installer packaging, the same way `build/generate-sbom.ps1`/
  `build/scan-vulnerabilities.ps1` are separate utility scripts outside the main test run.
- 41 new tests across Domain (29), Application (6), and Persistence (6). Full solution: 2,064
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0041 (installer, upgrade, rollback, and release).

### Added — Stage 39: Optional Futures Risk and Execution

- `Domain.Futures.FuturesPreTradeRiskEngine` — the futures analog of `Risk.PreTradeRiskEngine`,
  running six checks unconditionally (`Permission`, `SafetyState`, `Leverage`,
  `LiquidationDistance`, `MaintenanceMargin`, `FundingAwareEdge`) and collecting every failing
  category into a `FuturesRiskDecision`. `FuturesOrderRequest.ReduceOnly` is the "reduce-only
  exits" mechanism the objective names: it exempts a request from the leverage/liquidation/
  funding-edge checks (which only guard against *new* risk) and is the one thing the safety-state
  and maintenance-margin checks still permit when the platform is degraded or margin is elevated.
- `Domain.Futures.FuturesLiquidationCalculator` — estimates an isolated-margin, one-way-mode
  position's liquidation price using Binance's own published simplified formula, and the resulting
  liquidation distance as a fraction of entry price. Deliberately an approximation (ignores fees,
  manually-added margin, and the real tiered maintenance-margin schedule — a single flat rate,
  `FuturesRiskParameters.MaintenanceMarginRate`, is used instead and documented as such).
- `Domain.Futures.FundingAwareEdgeCalculator` — the objective's "funding-aware edge": adjusts a
  strategy's raw expected edge for the funding cost (or rebate) a position will accrue over its
  expected holding period, via a simple additive model (no compounding, appropriate to funding's
  8-hour settlement cadence). `FuturesOrderRequest.ExpectedHoldingPeriods` is a required, explicit
  field — no hidden default, since funding cost scales directly with it.
- `Domain.Futures.FuturesCircuitBreakerEngine` — the objective's "Futures circuit breakers":
  evaluates a `FuturesAccountSnapshot` against maintenance-margin-ratio and unrealized-loss-ratio
  danger signals and, when a `SafetyStateMachine` is supplied, halts it via two new
  `Safety.SafetyTrigger` members (`FuturesMaintenanceMarginBreach`, `FuturesUnrealizedLossLimitExceeded`).
  Unlike spot's cooldown/lockout split, both checks always drive `SafetyState.Halted` — proximity
  to liquidation always requires an explicit operator recovery action.
- `Application.Futures.FuturesRiskEvaluationService`/`FuturesCircuitBreakerService` — fetch live
  evidence from stage 38's read-only futures clients and orchestrate the two new Domain engines,
  the same "orchestrate the pure Domain evaluator" pattern `LiveGating.RolloutReadinessService`
  already established. Registered in DI but not polled by any hosted service — no futures position
  feed exists yet to react to on a schedule.
- No futures order-execution client, coordinator, or gateway interface was added this stage — the
  objective names risk/circuit-breaker concepts, not an order-placement client (spot itself split
  its risk engine (stage 22) and order execution (stage 25) across two dedicated stages); no
  production code path in this codebase submits a futures order, and `SafetyCeilings.
  FuturesTradingPermitted` remains hard-coded `false`.
- 59 new tests across Domain (53) and Application (6). Full solution: 2,023 tests passing, 0
  warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0040 (optional futures risk and execution).

### Added — Stage 38: Optional USDS-M Futures Foundation

- `Domain.Futures`: `MarginType`/`PositionMode` enums, `FuturesSymbolInfo`/
  `FuturesExchangeInformation` (reusing `Exchange.RateLimitRule`/`SymbolTradingStatus`/
  `PriceFilter`/`LotSizeFilter` as-is — futures' filter/rate-limit wire shapes are identical to
  spot's), `MarkPriceSample`, `FundingRateEvent`, `OpenInterestSample`, `FuturesPosition`
  (reuses `Positions.PositionSide` as a nullable field — `null` represents Binance's one-way-mode
  `"BOTH"` sentinel), `FuturesAccountSnapshot` — all read-only value objects, no order-execution
  concept anywhere.
- `Domain.Futures.FuturesTradingGateEvaluator` — the objective's "margin/position-mode validation,
  isolated default and hard gating" made concrete: denies unless `SafetyCeilings.
  FuturesTradingPermitted` is true (always `false` today, unchanged by this stage), the account's
  `PositionMode` is `OneWay`, and every open position's `MarginType` is `Isolated`, reporting every
  failing condition at once. No production code calls this yet — it is the checkpoint a future,
  separately-approved stage's order-execution path must call first.
- `Application.Futures`: `IFuturesExchangeInfoClient`, `IFuturesMarkPriceClient`,
  `IFuturesFundingRateClient`, `IFuturesOpenInterestClient`, `IFuturesAccountClient` (read-only
  ports); `FuturesTradingGateService` orchestrates fetching live position-mode/position evidence
  and combining it with `SafetyCeilings.FuturesTradingPermitted` via the evaluator above.
- `Infrastructure.Binance`: `BinanceRestClientOptions.FuturesTestnet` (a third static instance,
  pointed exclusively at `https://testnet.binancefuture.com` — no mainnet futures configuration
  exists anywhere in this codebase), `BinanceFuturesTestnetApiCredentialReader` (its own vault key
  pair, distinct from both spot credential readers), `BinanceFuturesExchangeInfoClient`,
  `BinanceFuturesMarkPriceClient`, `BinanceFuturesFundingRateClient`,
  `BinanceFuturesOpenInterestClient`, `BinanceFuturesAccountClient`.
- `Service/Program.cs` — five new read-only futures client registrations sharing one lazily-
  constructed `ResilientHttpRequestExecutor`, plus `FuturesTradingGateService`; no futures
  order-execution client, coordinator, or gateway interface registered anywhere, per the master
  prompt's "futures remain disabled until separately approved" rule.
- 68 new tests across Domain (44), Application (5), and Infrastructure (19). Full solution: 1,964
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0039 (optional USDS-M futures foundation).

### Added — Stage 37: Testnet Readiness and Live Gating

- `Domain.LiveGating.SoakEvaluator`/`SoakCriteria`/`SoakResult` — evaluates a
  `Reporting.PerformanceReport` (stage 34) plus elapsed duration against optional minimum-duration,
  minimum-trade-count, and maximum-drawdown thresholds, reusing the report type directly rather than
  duplicating statistics logic. Used for both the paper-trading and Testnet-soak gates.
- `Domain.LiveGating.ShadowGateEvaluator`/`ShadowGateCriteria`/`ShadowGateResult` — evaluates a list
  of `PaperTrading.ShadowDecisionRecord` (stage 30) against optional minimum-decision-count and
  maximum-rejection-rate thresholds.
- `Domain.LiveGating.RolloutReadinessReport` — combines the walk-forward promotion gate (stage 29),
  both soak gates, and the shadow gate into one verdict. `IsReady` deliberately requires all four
  sub-gates to pass with no way to configure one away, unlike every prior "criteria" type in this
  codebase — gated live rollout itself is mandatory per the master prompt, not a tunable.
  `Application.LiveGating.RolloutReadinessService` (static) orchestrates calling all four evaluators.
- `Domain.Security.MachineBoundUnlock`/`MachineBoundUnlockRegistry` — a time-limited
  (`Instant`-based expiry) and machine-bound (exact string match) grant of live-trading authority.
  Revocation is permanent and one-way, the same "no un-revoke" convention `TrustedSigner.Revoke`
  (stage 35) established. The registry allows at most one active grant at a time.
- `Application.Security.IMachineIdentityProvider` port;
  `Infrastructure.Security.MachineIdentityProvider` implementation — reads the Windows-generated,
  per-installation `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid` registry value (falling back
  to `Environment.MachineName`), then SHA-256-hashes it so the opaque machine id never leaks the raw
  GUID or hostname.
- `Application.Security.LiveTradingUnlockService` — the single entry point for granting/revoking
  live-trading authority. Deliberately holds no `AuthorizationService` dependency of its own
  (authorization happens exactly once, in `Service.IpcLiveGatingHostedService`, matching
  `TradeControlService`'s existing separation). Every successful `RequestUnlock` immediately clamps
  `PolicyEngine` to a mandatory manual micro-size phase (0.1% risk per trade, $10 max order
  notional) via the existing `PolicyOverride` mechanism — no new sizing concept was needed.
  `GraduateFromMicroSize` is a deliberate, separate operator action to escalate past micro-size.
- `Application.Security.LiveTradingAutoRevocationMonitor` +
  `Service.LiveTradingAutoRevocationMonitorHostedService` (5-second poll) — automatically revokes a
  currently-active unlock the instant `SafetyStateMachine` trips to `Halted` or `EmergencyStopped`,
  raising a Critical alert through `NotificationDispatcher`. A periodic poll, not an event
  subscription, matching the `ClockJumpMonitor`/`AuditIntegrityMonitor` shape (stages 35/36) since
  `SafetyStateMachine`/`CircuitBreakerEngine` are pure Domain types with no eventing mechanism.
- `Contracts.Ipc`: `LiveGatingRequest`/`LiveGatingResponse`/`ILiveGatingIpcClient`/
  `LiveGatingIpcClient`/`LiveGatingIpcServer` — the sixth "one pipe, one operation-discriminated
  request/response" IPC channel in this codebase. `GetRolloutReadiness` always reports
  `ReadinessReportAvailable = false` with a specific reason — no live orchestration loop or
  persisted trade history exists yet to feed it, the same honest-minimal-contract precedent stage
  34/35 already established for equivalent gaps.
- `Service.IpcLiveGatingHostedService` — performs the `Permission.ActivateLiveMode` authorization
  check for `RequestUnlock` before calling into `LiveTradingUnlockService`.
- `Desktop.ViewModels.LiveGatingViewModel` + a new "Live Gating" tab in `MainWindow.xaml` (Request
  Unlock rendered in a deliberately alarming firebrick/bold style, matching stage 33's emergency
  controls).
- 92 new tests across Domain/Application/Infrastructure/Contracts/Desktop. Full solution: 1,899
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0038 (Testnet readiness and live gating).

### Added — Stage 36: Resilience, Chaos, Performance, and Soak Testing

- `Domain.Diagnostics.ClockJumpDetector` (+ `ClockJumpFinding`/`ClockJumpDirection`) — the one
  genuine production gap this stage's objective named: detects the local system clock itself
  jumping (any backward movement, or a forward jump beyond a configurable tolerance), distinct
  from `ExchangeClockDriftReadinessCheck`'s local-vs-exchange-time comparison.
  `Application.Diagnostics.ClockJumpMonitor` wires it to `NotificationDispatcher`, raising a
  Critical alert on detection — the same pattern `Audit.AuditIntegrityMonitor` (stage 35)
  established, applied to a ~1-second heartbeat-matching cadence via the new
  `Service.ClockJumpMonitorHostedService` rather than a 30-minute interval.
- New `tests/*/Resilience/` folders across Domain, Application, Infrastructure, and Persistence —
  chaos/soak coverage against every other mechanism the stage's objective names, all of which
  already existed from stages 07–35 with only thin adversarial coverage:
  - **Process kills**: repeated kill-without-clean-shutdown cycles against a real SQLite database,
    plus a crash → clean run → crash sequence proving recovery is genuine, not incidental.
  - **Network loss / limits**: mixed-failure-sequence recovery (429 → 5xx → transport exception →
    success within one call), a 100-call sustained-flakiness soak, and an
    `ExponentialBackoffCalculator` overflow-safety check at `int.MaxValue` attempts.
  - **Revoked key / cascading failure**: five simultaneously-failing readiness checks in one
    probe, plus confirmation that `OperationCanceledException` from a check propagates rather than
    being swallowed as a fake Unhealthy result.
  - **Duplicate/out-of-order events**: `OrderBook` network-loss-then-resync recovery, a
    same-diff-redelivered-50-times storm, scrambled-arrival recovery via Binance's documented
    buffer-and-replay procedure, and a 5,000-event `UserDataEventDeduplicator` burst proving
    bounded-capacity eviction genuinely evicts.
  - **Disk/database failures**: live-database tampering (not just backup-file tampering, which was
    already covered) detected end-to-end through `AuditLogRepository.VerifyChainIntegrityAsync` —
    the exact dependency `AuditIntegrityMonitor` calls in production — plus a backup destination
    that can never be created.
  - **Performance/memory soak**: 500-iteration `ProcessResourceMonitor`/`DiskSpaceReadinessCheck`
    runs and a 5,000-entry `TradeApprovalQueue` soak proving data integrity under sustained
    load — deliberately *not* asserting boundedness, since silently evicting a trade awaiting
    operator sign-off would be a safety defect, not a memory optimization.
- 50 new tests. Full solution: 1821 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests`
  unchanged at 9 tests. The full suite was run twice consecutively to confirm none of the new
  concurrency/timing-sensitive tests are flaky.
- ADR 0037 (resilience, chaos, performance, and soak testing).

### Added — Stage 35: Security Hardening, SBOM, and Signed Plugins

- `Domain.Security.TrustedSignerRegistry` — the trusted-signer certificate list ADR 0002 and
  ADR 0018 both deferred here. Fail-closed by default (empty = trusts nothing); add/revoke are two
  explicit, separately audited operations (key rotation = add new + revoke old), never an in-place
  replacement. Shared by both strategy-plugin signing and application-update signing.
- `Domain.Strategies.StrategyManifestVerifier`/`StrategyInstance` gain trusted-signer-registry
  verification (`VerifyAgainstTrustedSigners`, a new `Validate(TrustedSignerRegistry, ...)`
  overload) alongside the existing, untouched single-key `Validate(ECDsa, ...)` overload.
- `Domain.Updates.UpdatePackageManifest`/`Signer`/`Verifier` — signed application update packages,
  mirroring `StrategyManifest`'s exact ECDSA/SHA-256 signing mechanism for a different artifact.
  Verification also checks the manifest's declared package hash against the bytes actually
  downloaded, so a validly-signed manifest can never vouch for substituted package bytes.
- `Domain.Security.SecretPatternScanner` — value-shape secret detection for free text (PEM private
  key headers, AWS-shaped access key ids, Bearer tokens, labelled `key`/`secret`/`token`/`password`
  assignments), deliberately distinct from the existing name-based `SecretFreeGuard`/
  `SensitiveDataRedactor` checks and deliberately never flagging bare hex/base64 content (which
  would false-positive on this platform's own audit-chain hashes).
- `Application.Configuration.ConfigurationImporter` — secure imports: a 64 KB document-size cap and
  a `SecretPatternScanner` pass, both ahead of JSON parsing, satisfying
  docs_governance/05_Security_Standards.md's "hostile-input treatment for imported settings."
- `Application.Audit.AuditIntegrityMonitor` + `Service.AuditIntegrityMonitorHostedService` — the
  anti-tamper policy: wires the durable audit log's pre-existing, previously-uncalled
  `VerifyChainIntegrityAsync` (stage 07) to a 30-minute periodic check that raises a Critical alert
  through stage 34's `NotificationDispatcher` on any detected tamper.
- `Domain.SupplyChain`/`Infrastructure.SupplyChain` — a minimal, self-authored, CycloneDX-shaped
  software bill of materials built directly from `Directory.Packages.props` (ADR 0002's pinned-
  dependency source of truth), and a dependency-vulnerability scanner wrapping the .NET SDK's own
  `dotnet list package --vulnerable` advisory-feed check via an injectable `IProcessRunner` (fully
  unit-testable against canned CLI output, no live network call in the test suite).
- `build/generate-sbom.ps1` / `build/scan-vulnerabilities.ps1` — thin, untested wrapper scripts
  (matching `build.ps1`/`test.ps1`/`clean.ps1`'s own precedent) invoking the tested logic above.
- `NuGet.config`'s `signatureValidationMode` deliberately remains `accept`, not escalated to
  `require` — doing so safely needs a network-verified, maintained trusted-signer fingerprint list
  this environment cannot verify; documented as a known limitation in ADR 0036 rather than risking
  a broken `dotnet restore` for the whole team.
- 113 new tests across Domain/Application/Infrastructure, including adversarial cases (tampered
  signatures, revoked signers, a stolen signature transplanted onto different manifest content,
  oversized/secret-laden configuration imports, malformed vulnerability-scan JSON). Full solution:
  1771 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0036 (security hardening, SBOM, and signed plugins).

### Added — Stage 34: Alerts, Notifications, and Reports

- `Domain.Alerts.Alert`/`AlertDeduplicator` — a time-windowed suppressor keyed on a stable
  `DedupeKey`, deliberately a different mechanism from `Account.UserDataEventDeduplicator`'s
  exact-value dedup (a recurring alert condition firing repeatedly is the expected case to
  suppress, not distinct events to deduplicate). The window is measured from the last *allowed*
  send, not the first.
- `Domain.Reporting.PerformanceReport`/`PerformanceReportBuilder` — win rate, realized P&L, fees,
  max drawdown, average win/loss, profit factor, and net return, built directly from stage 28's
  `Backtesting.BacktestTrade`/`EquityCurvePoint` lists (no dependency on `BacktestResult` or
  `SimulatedLedgerSnapshot`, works identically for either without an adapter).
- `Application.Notifications.NotificationDispatcher` — fans an `Alert` out to every registered
  `INotificationChannel`; one channel throwing or failing never blocks the rest (the same
  "collect every outcome" pattern `TradeControlService.TriggerEmergencyStopAsync` established).
  Every alert is recorded into `AlertHistory`, suppressed or not.
- `Infrastructure.Notifications` — four channels, each disabled by default: `WebhookNotificationChannel`,
  `TelegramNotificationChannel` (+ `TelegramBotCredentialReader`), `SmtpEmailNotificationChannel`
  (+ `SmtpCredentialReader`, uses the BCL's `SmtpClient` rather than a third-party mail package),
  and `WhatsAppWebhookNotificationChannel` (the objective's "optional" adapter — a thin
  specialization of the webhook shape). Unlike `Binance.BinanceApiCredentialReader`, the new
  credential readers return `null` on a missing/blank credential rather than throwing — a
  notification channel must never let a configuration gap become an unhandled exception.
- `Contracts.Ipc.AlertsRequest`/`AlertsResponse` — one pipe, one operation-discriminated request
  covering `GetRecentAlerts`/`GenerateReport`, mirroring the established Health/Dashboard/Policy/
  TradeControl shape.
- `Service.IpcAlertsHostedService` — `GenerateReport` always reports `ReportAvailable = false`
  with a specific reason (no live orchestration loop or persisted trade history exists in this
  build yet, the same gap ADR 0032/0033/0034 already documented). `Program.cs` registers a
  dedicated `notificationHttpClient` (deliberately separate from the Binance-configured one, to
  avoid a layering violation) and wires all four channels, `AlertDeduplicator`, `AlertHistory`,
  and `NotificationDispatcher` (15-minute suppress window). `IpcTradeControlHostedService.EmergencyStop`
  now raises a real `Critical`/`TradeControl` alert through `NotificationDispatcher` — the one
  genuine, live-triggered alert path in this build.
- `Desktop.ViewModels.AlertsViewModel`, `Desktop.Notifications.WindowsToastNotifier`
  (`NotifyIcon.ShowBalloonTip`, Desktop-only since a Session 0 Windows Service has no desktop to
  toast on), and a fifth `MainWindow` tab (recent-alerts grid, performance-report panel).
  `AlertsViewModel` tracks seen `AlertId`s so a refresh never re-toasts an alert already shown.
- 82 new tests across five projects covering normal, boundary, failure, concurrency, and recovery
  scenarios. Full solution: 1683 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests`
  unchanged at 9 tests.
- ADR 0035 (alerts, notifications, and reports).

### Added — Stage 33: Trade Control, Emergency Actions, and Approvals

- `Domain.Security.Permission` gains `ApproveTradeIntent` (dangerous — commits new real capital,
  same tier as `ActivateLiveMode`) and `ManageTradeExecution` (not dangerous — pause/resume/
  cancel/controlled-close only ever pause, remove, or reduce existing exposure, the same
  reasoning `Permission.EmergencyStop` already established: a risk-reducing action must never be
  made harder to invoke).
- `Application.TradeControl.TradeControlService` — orchestrates pause/resume
  (`Bot.BotStateMachine.Pause`/`Resume`), order cancellation
  (`Execution.OrderExecutionCoordinator.CancelAsync`), operator-initiated controlled close (a
  full-quantity opposite-side market order, deliberately bypassing entry-oriented pre-trade risk
  checks since it can only ever shrink an existing position), a latched emergency stop (both
  `BotStateMachine` and `Safety.SafetyStateMachine` into `EmergencyStopped` — only exitable via a
  full restart), and an `OperatingMode`-aware routing decision for risk-approved trade intents:
  `LiveAutonomous` submits immediately, `LiveManual` queues in the new `TradeApprovalQueue` for
  operator sign-off. Every capability delegates to logic that already existed before this stage —
  this class adds only routing and sequencing, never a second copy of any rule.
- `Contracts.Ipc.TradeControlRequest`/`TradeControlResponse` — one pipe, one operation-
  discriminated request covering Pause/Resume/EmergencyStop/GetPendingApprovals/
  ApproveTradeIntent/RejectTradeIntent/RequestReauthChallenge/VerifyReauthChallenge, mirroring
  stage 32's `PolicyRequest` shape.
- `Service.IpcTradeControlHostedService` — resolves the acting subject's role via
  `Application.Security.UserDirectory` (fail closed: an unrecognized subject is denied) and
  authorizes every action via `AuthorizationService` before dispatching. `Program.cs` registers
  `SafetyStateMachine` (constructed but never registered until now) and the complete owner
  re-authentication system (`UserDirectory`, `IWindowsIdentityProvider`,
  `IOwnerCredentialVerifier`, `OwnerReauthenticationService`, `AuthorizationService`) for the
  first time — all built in an earlier security-standards stage with zero consumers until now.
- `Desktop.ViewModels.TradeControlViewModel` and a fourth `MainWindow` tab: pause/resume controls,
  a latched Emergency Stop button (no re-authentication, by design), the owner re-authentication
  challenge/verify flow via a `PasswordBox`, and the pending-approvals grid with Approve/Reject.
- No changes to `TradeIntent`'s state machine, `BotStateMachine`, `SafetyStateMachine`,
  `OrderExecutionCoordinator`, or any existing Security type — every one is reused exactly as
  already built and tested; no new `TradeIntentState` was added ("pending operator approval" is
  tracked entirely by `TradeApprovalQueue`'s own membership, not the intent itself).
- No open orders/positions are tracked anywhere yet (no live orchestration loop or persisted
  store — the same gap ADR 0032/0033 already documented), so `EmergencyStop` currently cancels/
  closes an honestly empty list; the mechanism is real and fully tested directly against
  `TradeControlService`, it simply has nothing to act on yet in this build.
- 48 new tests across four projects covering normal, boundary, failure, concurrency, and recovery
  scenarios. Full solution: 1600 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests`
  unchanged at 9 tests.
- ADR 0034 (trade control, emergency actions, and approvals).

### Added — Stage 32: Charts, Strategy Settings, and Risk Settings

- `Application.Configuration.PolicySettingsService` — a thin facade over `PolicyEngine` (built
  stage 06, registered in the Service host stage 31): query the current `EffectivePolicy` and its
  full versioned change history, apply an operator override, or roll back to a previous version.
  Converts raw operator input into Domain value objects and reports construction/rollback
  failures as a `PolicyChangeResult` rather than propagating — `PolicyEngine`'s own clamping logic
  is untouched and remains the sole source of truth for what's safe.
- `Application.Charting.ChartDataService` — real, on-demand OHLCV candle fetch for one symbol via
  the already-wired `IKlineHistoryClient`, reused from stage 31's dashboard scanner.
- `Contracts.Ipc`: a policy channel (`PolicyRequest`/`PolicyResponse`, `PolicySnapshotDto` with
  per-field `EffectiveSettingDto` showing each setting's source, `PolicyChangeRecordDto` history)
  and a chart channel (`ChartRequest`/`ChartResponse`, `ChartCandleDto`, `TradeMarkerDto`) — two
  new named pipes mirroring the existing Health/Dashboard pattern. Trade markers are always
  reported unavailable (`TradeMarkersAvailable = false`) — no persisted trade history exists
  anywhere in this codebase yet, the same honest-unavailable reasoning ADR 0032 already applied to
  the dashboard's exposure/P&L panels.
- `Service.IpcPolicyHostedService`/`IpcChartHostedService` — host the two new pipes, mapping
  Application-level results onto wire DTOs; `Program.cs` registers `PolicySettingsService`/
  `ChartDataService` as thin facades over already-registered ports.
- `Desktop.Charting.ChartRenderer`/`CandleShape` — a pure, hand-written (no third-party charting
  library) function converting a candle series into pixel-space candlestick geometry for direct
  XAML binding, continuing the `Mvvm/ObservableObject`/`RelayCommand` precedent of small, focused,
  hand-written UI plumbing over a new package dependency.
- `Desktop.ViewModels.ChartViewModel`/`SettingsViewModel` — new, independent view models (Dashboard
  from stage 31 unchanged); `MainWindow` restructured into a three-tab `TabControl` (Dashboard/
  Chart/Settings), each tab bound to its own view model. The settings tab shows every policy
  field's effective value and source, a change-history grid, an override submission form with
  client-side parse validation, and a rollback-by-version control.
- No changes to any Domain type; `PolicyEngine` itself is completely unchanged — this stage is a
  UI/IPC layer over already-tested stage 06 logic.
- 46 new tests across four projects covering normal, boundary, failure, concurrency, and recovery
  scenarios, with hand-verified candlestick geometry. Full solution: 1552 tests passing,
  0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- ADR 0033 (charts, strategy settings, and risk settings).

### Added — Stage 31: Windows Dashboard and Market Scanner

- `Contracts.Ipc.DashboardSnapshotRequest`/`DashboardSnapshotResponse`/`BalanceDto`/
  `ScannerEntryDto`, `IDashboardIpcClient`/`DashboardIpcClient`/`DashboardIpcServer` — a second,
  independent named pipe (`IpcPipeNames.Dashboard`) alongside the existing health channel, same
  framing/ACL/accept-loop shape as `HealthIpcServer`/`HealthIpcClient`, kept separate so a slow
  dashboard aggregation (real account/candle fetches) can never delay a health probe.
- `Application.Dashboard.DashboardSnapshotService` — composes overview/health (`BotStateMachine`,
  `HeartbeatTracker`, `ReadinessService` — already real since stage 07/08), balances (a real,
  signed `IAccountClient` query), and a market scanner + data-quality view (real, on-demand
  candles fetched via `IKlineHistoryClient` for `Configuration.TradingPolicy.AllowedSymbols`).
  Exposure, P&L, regime, signals, rejected opportunities, and circuit breakers are each reported
  through an explicit `*Available`/`*UnavailableReason` pair rather than a fabricated empty value
  — no live strategy/risk/execution orchestration loop or persisted trade/position history exists
  in this codebase yet to produce them; see ADR 0032.
- `Service.IpcDashboardHostedService` — hosts the dashboard pipe, mapping the Application-level
  snapshot onto the wire DTO, the same separation `IpcHealthHostedService` already keeps from
  `ReadinessService`. `Program.cs` registers `PolicyEngine` (Application, built stage 06) in the
  Service host for the first time, defaulting to `OperatingMode.Simulation` with an empty
  `AllowedSymbols` watchlist — the same conservative-base-default posture used everywhere else.
- `Desktop.MainViewModel` extended with dashboard properties (operating mode, balances, scanner,
  data quality, and the six honestly-unavailable panels) and a combined refresh that queries both
  IPC channels independently, so one channel's failure never corrupts the other's already-
  populated state; `MainWindow.xaml` restructured into a scrollable, sectioned layout with one
  panel per dashboard concern.
- 34 new tests across four projects covering normal, boundary, failure, concurrency, and recovery
  scenarios, plus new fakes (`FakeAccountClient`, `FakeKlineHistoryClient`, `FakeDashboardIpcClient`).
  Full solution: 1506 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged
  at 9 tests.
- ADR 0032 (Windows dashboard and market scanner).

### Added — Stage 30: Paper Trading and Shadow Mode

- `Domain.PaperTrading.PaperTradingEngine` — live-data simulated execution: processes one
  newly-closed candle at a time (`ProcessBar`) rather than replaying a pre-loaded historical
  array, mirroring stage 28's `BacktestEngine.Run` loop one iteration at a time. Every fill/fee/
  exit calculation is delegated to the same `Backtesting.ExecutionSimulator`,
  `Sizing.PositionSizingEngine`, `CircuitBreakers.CircuitBreakerEngine`, and
  `PositionManagement.ProtectiveExitTracker` already built in stages 23/24/26/28 — no formula is
  duplicated, only the incremental orchestration sequence is written independently. A stateful,
  lock-guarded class (following the `MarketRegimeTracker`/`ProtectiveExitTracker` precedent), not
  a pure function, since genuinely incremental live processing needs to remember state across
  calls.
- `Domain.PaperTrading.SimulatedLedger`/`SimulatedLedgerSnapshot` — a standalone simulated cash/
  trade/equity ledger, structurally separate from any real account/balance type (no reference
  anywhere to `Account.AccountSnapshot` or `Persistence`); reuses `Backtesting.BacktestTrade` and
  `Backtesting.EquityCurvePoint` directly rather than duplicating equivalent shapes.
- `Domain.PaperTrading.ShadowDecisionEngine`/`ShadowDecisionRecord` — shadow-mode decisioning:
  runs a `TradeIntent` through the real `Risk.PreTradeRiskEngine` and `Sizing.PositionSizingEngine`
  pipeline (deliberately *not* bypassed, unlike `BacktestEngine`/`PaperTradingEngine`, since shadow
  mode's whole purpose is proving that pipeline behaves correctly against live conditions before a
  strategy is trusted with real capital) and records the verdict plus an optional hypothetical
  fill price. Never constructs an `Orders.Order`, never calls
  `Application.Execution.IOrderGatewayClient`, never touches a ledger — a read-only record for an
  operator to review.
- No-live-order guarantee: neither engine references any order-gateway or exchange-facing type;
  combined with `TradingBot.Domain` having zero `ProjectReference`s to Infrastructure/Application
  (unchanged since stage 28, enforced by `TradingBot.ArchitectureTests`), neither can place a live
  order even if misused.
- No changes to any stage 2-29 type; no Application/Infrastructure/Persistence/Contracts/Service/
  Desktop changes — this stage delivers paper trading and shadow-mode decisioning as pure
  `TradingBot.Domain` components. Streaming real live candles into `PaperTradingEngine` and wiring
  `ShadowDecisionEngine` to a live account/order-book snapshot are future Application-layer
  concerns.
- 25 new Domain tests across three files (`SimulatedLedgerTests`, `PaperTradingEngineTests`,
  `ShadowDecisionEngineTests`) covering normal, boundary, failure, concurrency, and recovery
  scenarios with hand-verified expected values; `PaperTradingEngineTests` mirrors
  `BacktestEngineTests`' own scenarios bar-for-bar to prove the incremental and batch paths agree.
  Full solution: 1488 tests passing, 0 warnings, 0 errors.
- ADR 0031 (paper trading and shadow mode).

### Added — Stage 29: Walk-Forward, Stress, and Overfitting Analysis

- `Domain.Validation.WalkForwardEngine` — partitions a candle series into sequential, non-
  overlapping folds and runs `Backtesting.BacktestEngine.Run` independently on each one (every fold
  starts from the same initial equity, never chained), producing a `WalkForwardResult` with a
  stability score (fraction of folds that were individually profitable), an aggregate win rate, and
  the single worst per-fold drawdown. "Out-of-sample" here means temporally disjoint folds a fixed-
  parameter strategy was not tuned on — this codebase has no parameter-fitting optimizer yet, so the
  classic "fit on in-sample, test on out-of-sample" definition is deliberately not claimed; see ADR
  0030 for the full reasoning.
- `Domain.Validation.MonteCarloEngine` — bootstrap-resamples a completed backtest's per-trade
  realized PnL sequence to estimate the distribution of outcomes, reporting P5/P50/P95 final equity
  and max drawdown. The one deliberately stochastic engine in the platform; a caller-supplied seed
  makes every call fully reproducible.
- `Domain.Validation.SensitivityAnalyzer` — perturbs one numeric strategy parameter by a configured
  fraction and re-runs the backtest, reporting the resulting change in final equity. A strategy
  whose result swings sharply for a small parameter nudge is a classic overfitting signature.
- `Domain.Validation.RegimeAttributionAnalyzer` — groups a backtest's closed trades by the
  `Regime.MarketRegime` active at each trade's exit time (via a caller-supplied regime-by-timestamp
  map), aggregating trade count, total realized PnL, and win rate per regime.
- `Domain.Validation.StressTestEngine` — re-runs a backtest once per `StressScenario`, each pairing
  a worsened `SimulatedExecutionConfig` with an optional multiplicative price shock applied to every
  candle's OHLC, to measure how much a strategy degrades under adverse execution and/or price
  conditions.
- `Domain.Validation.PromotionGate` — evaluates a `WalkForwardResult` against configurable
  `PromotionCriteria` thresholds (min folds, min stability score, min aggregate win rate, max worst
  drawdown), collecting every failing criterion rather than stopping at the first. Advisory only: it
  returns a pass/fail verdict with reasons and never itself changes `Configuration.OperatingMode` —
  advancing a strategy through the mandated rollout sequence remains a deliberate, human-gated
  decision for whatever layer consumes this result.
- No changes to any stage 2-28 type; no Application/Infrastructure/Persistence/Contracts/Service/
  Desktop changes — this stage delivers the validation suite as pure `TradingBot.Domain` components
  layered entirely on top of stage 28's `BacktestEngine`.
- 53 new Domain tests across six files, one per engine, covering normal, boundary, failure,
  concurrency, and reproducibility/recovery scenarios with hand-verified expected values throughout.
  Full solution: 1463 tests passing, 0 warnings, 0 errors.
- ADR 0030 (walk-forward, stress, and overfitting analysis).

### Added — Stage 28: Backtesting Engine

- `Domain.Backtesting.BacktestEngine` — deterministic, event-driven replay of one strategy against
  one symbol's historical candle series. Integrates `Sizing.PositionSizingEngine`,
  `CircuitBreakers.CircuitBreakerEngine`, and `PositionManagement.ProtectiveExitTracker` directly
  (each needs only data a backtest naturally produces); `Risk.PreTradeRiskEngine` is deliberately
  not part of this pipeline since most of its checks need exchange/account/regime data a backtest
  has no faithful way to synthesize — a strategy-proposed `TradeIntent` is trusted directly,
  explicitly safe because backtesting has zero real capital at risk.
- `Domain.Backtesting.ExecutionSimulator` — deterministic fee/spread/slippage/liquidity formulas
  with no randomness anywhere, which is what makes reproducibility automatic rather than merely
  tested: the same candles and config always produce the same fills, no seeded PRNG needed.
- No look-ahead is structural: at bar `i`, a strategy receives exactly `candles[0..i]` via a
  freshly-built list each bar — never a reference to the full series. Proved directly by a test
  that records exactly what a strategy observed at every one of ten bars.
- Latency (`SimulatedExecutionConfig.LatencyBars`, minimum 1) delays an entry order's fill by a
  configurable number of bars, priced off that later bar's open; partial fills are constrained by
  a configurable fraction of each bar's own volume and accumulate correctly across multiple bars
  until fully filled.
- Protective exits (stop-loss, trailing, break-even, take-profit, time-stop) are evaluated against
  each bar's close only, not intrabar high/low — a deliberate, documented simplification avoiding
  the ambiguity of not knowing which of two intrabar levels was touched first without tick data.
- New types: `SimulatedExecutionConfig`, `BacktestConfig`, `ExitReason`, `BacktestTrade`,
  `EquityCurvePoint`, `BacktestResult` (final equity, trade list, equity curve, win rate, total
  fees, max drawdown).
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage
  delivers the backtesting engine as pure `TradingBot.Domain` components; loading real historical
  candles into a `BacktestConfig` is a future Application-layer concern.
- 26 new Domain tests (`BacktestEngineTests`, `ExecutionSimulatorTests`) covering the full
  open-manage-close lifecycle, fees on every fill, latency-delayed fills, multi-bar partial fills,
  the no-look-ahead proof, circuit-breaker-halted entries, forced end-of-backtest closure, config
  validation, exact-equality reproducibility, and a 20-way concurrent run test. Test-writing caught
  and fixed two real bugs: `Order.RecordFill` was called without first transitioning the order
  through `Accept` (fills are only valid from `Accepted`/`PartiallyFilled`, not `Submitted`), and
  `BacktestResult.TotalFees` originally summed only exit trades' fees, silently omitting every
  entry fill's fee. Full solution: 1417 tests passing, 0 warnings, 0 errors.
- ADR 0029 (backtesting engine).

### Added — Stage 27: Reconciliation, Restart, and Manual Trade Detection

- `Domain.Reconciliation.ReconciliationEngine` — compares this platform's own tracked orders/
  positions against exchange-reported state and produces one `ReconciliationMismatch` per
  discrepancy, built on "exchange authority": every auto-resolvable `ReconciliationAction`
  (`UpdateLocalOrderStatus`, `RecordExternalTrade`, `AdjustPositionCostBasis`) updates *local*
  state to match the exchange, never the reverse.
- External/manual trade detection: an exchange order with no matching local `Orders.Order` (by
  client order id) is recorded as `TradeSource.External`; if it affects a tracked position, its
  cost-basis impact is computed automatically.
- `Domain.Reconciliation.CostBasisReconciler.ApplyExternalFill` — previews the corrected
  quantity/average-entry-price/realized-PnL for a position after merging one external fill,
  mirroring `Positions.Position.Increase`/`Reduce`'s own arithmetic exactly (verified by direct
  cross-check tests) rather than an independently-derived formula. A fill large enough to flip a
  position's direction is refused, surfaced as requiring manual review instead of guessed at.
- Crash recovery: `ReconciliationContext.PreviousShutdownWasUnclean` — finally a consumer for
  `Bot.StartupMarker.DetermineIfPreviousShutdownWasUnclean` (computed since stage 5, unused until
  now) — escalates *any* mismatch found during a startup reconciliation pass to
  `ReconciliationReport.SystemHaltRequired`, even an otherwise auto-resolvable one, so trading
  cannot silently resume on state that survived a crash without an operator confirming it first.
- When a halt is required and a `Safety.SafetyStateMachine` is supplied, the engine halts it via
  the pre-existing `SafetyTrigger.UnresolvedReconciliationMismatch` (stage 2, unused until now),
  guarded by `CanTransitionTo` — the third stage (after 24 and 26) to follow this precedent.
- New types: `TradeSource`, `MismatchKind`, `ReconciliationAction`, `PositionCostBasisAdjustment`,
  `ReconciliationMismatch`, `ReconciliationContext`, `ReconciliationReport`.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage
  delivers the reconciliation/detection logic as pure `TradingBot.Domain` components; fetching
  live exchange state and running this on a startup/continuous schedule is a future Application/
  Service-layer concern.
- 26 new Domain tests (`ReconciliationEngineTests`, `CostBasisReconcilerTests`) covering every
  mismatch category, crash-recovery escalation (with/without an unclean shutdown, and outside a
  startup pass), live `SafetyStateMachine` integration, a detect-then-correct-then-clean recovery
  sequence, a 50-way concurrency test, and cost-basis cross-validation against `Position.Increase`/
  `Reduce`'s real results. Full solution: 1397 tests passing, 0 warnings, 0 errors.
- ADR 0028 (reconciliation, restart, and manual trade detection).

### Added — Stage 26: Position Management, Protective Exits

- `Domain.PositionManagement.ProtectiveExitTracker` — a mutable, lock-protected, per-position
  entity managing a position's protective exit plan over its lifetime: an initial stop, a
  favorable-only trailing stop, a one-time break-even move, multi-level partial take-profits, and
  a time stop. `Evaluate` always resolves to at most one action per call (stop-loss/trailing/
  break-even outranks take-profit, which outranks the time stop), and dust handling bumps a
  partial exit up to a full one whenever the configured fraction would leave a remainder below the
  exchange's minimum tradable quantity.
- Single-owner exits, structurally: `TryClaimExit`/`ReleaseExit` give at most one caller exclusive
  rights to act on a fired decision at a time, so two racing evaluators (or a retry racing the
  original attempt) can never both submit an exit order for the same position.
- A trailing/break-even stop can only ever move in the protective direction —
  `ApplyIfMoreFavorable` is the single code path that changes the stored stop, and it rejects any
  candidate that would loosen protection, the same "structural, not merely tested" guarantee
  stage 21 established for anti-martingale DCA sizing.
- `Domain.PositionManagement.ProtectiveCoverageVerifier` — verifies every open position actually
  has active protective coverage, and (mirroring stage 24's `CircuitBreakerEngine` precedent)
  actively halts a supplied `Safety.SafetyStateMachine` via the pre-existing
  `SafetyTrigger.MissingProtectiveOrder` when coverage is missing, guarded by `CanTransitionTo` so
  an already-Halted machine is never re-triggered.
- New types: `ExitLevel`, `TrailingStopConfig`, `BreakEvenConfig`, `TimeStopConfig`,
  `ProtectiveExitPlan`, `ExitActionKind`, `ExitDecision`.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage
  delivers the position-management domain model as pure `TradingBot.Domain` components; wiring a
  tracker per live position to real price ticks is a future Application-layer concern.
- 31 new Domain tests (`ProtectiveExitTrackerTests`, `ProtectiveCoverageVerifierTests`) covering
  long/short stops/targets/trailing/break-even/time-stops, the never-moves-backward trailing
  guarantee under sequential and concurrent price feeds, dust bump-to-full, a 50-way concurrent
  single-owner claim race, a claim/release recovery path, and coverage verification with live
  `SafetyStateMachine` integration. Test-writing caught and fixed a real bug: `ProtectiveExitPlan.Create`
  incorrectly summed take-profit fractions across levels and rejected valid "take half, then take
  the rest" plans, since each level's fraction is relative to the quantity remaining when it
  fires, not the original size. Full solution: 1371 tests passing, 0 warnings, 0 errors.
- ADR 0027 (position management, protective exits).

### Added — Stage 25: Order Execution State Machine, Testnet

- `Application.Execution.OrderExecutionCoordinator` — drives `Orders.Order` (stage 2) against a
  real exchange for the first time: `SubmitAsync` builds and submits an order for an already-
  `Approved` `TradeIntent`, `CancelAsync` requests cancellation, and `ApplyOrderUpdate` reactively
  reconciles partial/full fills and terminal status from the stage 10 user-data stream's
  `OrderUpdateEvent`.
- Unknown-state resolution: an ambiguous submission/cancellation failure (the resilient executor
  exhausted retries without a definitive response) is never guessed at — the coordinator queries
  the exchange by the order's own deterministic client id and reconciles to whatever it finds
  (accepted after all, or genuinely never received), leaving the order `Submitted` only if that
  resolution query is itself still ambiguous.
- `Domain.ValueObjects.ClientOrderId.FromTradeIntent(TradeIntentId, attempt)` — a deterministic
  idempotency-key factory alongside the existing random `NewId()`; the same intent/attempt pair
  always produces the same id, which is what makes unknown-state resolution's exchange query
  meaningful.
- New `Application.Execution` port: `IOrderGatewayClient` (`PlaceOrderAsync`/`TryGetOrderAsync`/
  `CancelOrderAsync`), `OrderPlacementRequest`, `ExchangeOrderAck`, `ExchangeOrderFill`,
  `OrderRejectedException` — kept entirely separate from `Account.IAccountClient`, whose own
  contract is deliberately read-only.
- `Infrastructure.Binance.BinanceTestnetOrderGatewayClient` — the only implementation of
  `IOrderGatewayClient` in this codebase, wired exclusively against
  `BinanceRestClientOptions.Testnet` (new: `https://testnet.binance.vision`) with its own dedicated
  vault credential pair (`BinanceTestnetApiCredentialReader`). No production order-placement client
  is registered anywhere — per the master prompt's "do not enable unrestricted live trading" rule,
  there is no code path in this codebase to a real order today.
- Market and limit order workflows, correct time-in-force wire mapping (GTC/IOC/FOK, omitted
  entirely for market orders per Binance's own contract), and definite-rejection handling (a
  parsed Binance error code/message transitions the order to `Rejected`, distinct from an ambiguous
  failure).
- `Program.cs`: a second, independently-configured `HttpClient`/`ResilientHttpRequestExecutor`
  pair for testnet order execution, entirely separate from the existing mainnet wiring.
- 37 new tests across three projects (`ClientOrderIdTests` extended, new
  `BinanceTestnetOrderGatewayClientTests`, new `OrderExecutionCoordinatorTests`) covering
  submission, deterministic ids, rejection, all three unknown-state-resolution outcomes,
  cancellation, reactive fill reconciliation, and concurrent submission. Full solution: 1340 tests
  passing, 0 warnings, 0 errors.
- ADR 0026 (order execution state machine, testnet).

### Added — Stage 24: Loss, Drawdown, and Circuit Breakers

- `Domain.CircuitBreakers.CircuitBreakerEngine` — evaluates realized trading performance against
  eight named limit categories (per-trade, daily, weekly, rolling, drawdown, consecutive-loss,
  strategy, symbol) and, when a `Safety.SafetyStateMachine` is supplied, drives it directly:
  system-wide `Lockout`-tier breaches (per-trade, daily, weekly, drawdown) call `Halt`;
  `Cooldown`-tier breaches (rolling, consecutive-loss) call `ReportDegraded` and produce an
  `ActiveCooldown` with a fixed, automatic expiry. Every transition is guarded by the machine's
  own `CanTransitionTo`, so an already-Halted/EmergencyStopped machine is never re-triggered.
- New `Domain.CircuitBreakers` types: `CircuitBreakerKind`, `CircuitBreakerScope` (System vs.
  Strategy vs. Symbol), `CircuitBreakerAction` (Cooldown vs. Lockout), `ClosedTradeOutcome` (a
  lightweight realized-PnL projection, distinct from `Positions.Position`/`Account.TradeRecord`),
  `ActiveCooldown`, `CircuitBreakerParameters`, `CircuitBreakerContext`, `CircuitBreakerOutcome`,
  `CircuitBreakerEvaluation`.
- `Safety.SafetyTrigger` (stage 2) extended with 5 new members for the new system-wide breaker
  kinds; `SevereDrawdown` (already present since stage 2) is reused directly for the drawdown
  breaker.
- `DailyLoss` always reuses `Configuration.TradingPolicy.MaxDailyLossPercent` rather than a
  duplicated setting — `Configuration.SafetyCeilings.MaxDailyLossPercent`'s own stage-3 doc
  comment already named this exact stage as its consumer.
- Strategy/symbol-scoped breaches never touch the (inherently system-wide) `SafetyStateMachine` —
  they are surfaced via `CircuitBreakerEvaluation.HaltedStrategies`/`HaltedSymbols` for a future
  stage to wire into per-strategy/per-symbol enforcement (e.g. `Strategies.StrategyInstance.Pause`).
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage
  delivers the circuit-breaker engine as a pure `TradingBot.Domain` component; live trade-history/
  equity-curve tracking and cooldown persistence between evaluations are deferred to a future
  Application-layer caller, matching stages 22-23's scope shape.
- 29 new Domain tests (`CircuitBreakerEngineTests`) covering one pass/fire pair per breaker kind,
  window-boundary exclusion (daily calendar-date, weekly/rolling trailing windows), scoped halts
  that leave the system running, live `SafetyStateMachine` integration (halt, degrade,
  already-halted no-op, lockout-over-cooldown priority), a cooldown-expiry recovery pair, and a
  50-way concurrent evaluation test. Full solution: 1310 tests passing, 0 warnings, 0 errors.
- ADR 0025 (loss, drawdown, and circuit breakers).

### Added — Stage 23: Position Sizing and Exposure Engine

- `Domain.Sizing.PositionSizingEngine` — determines the final executable quantity for a
  risk-approved `TradeIntent`. Computes a starting quantity from exactly one of four named
  methods (Fixed, EquityPercent, FixedFractional, Volatility), then runs every method's result
  through one universal pipeline: never exceed the strategy's own requested quantity, respect
  `Configuration.SafetyCeilings`/`TradingPolicy` notional caps, respect portfolio/symbol/
  quote-asset/correlation exposure headroom, respect the concurrent-open-position limit, and round
  to the exchange's own lot-size/notional filters.
- New `Domain.Sizing` types: `PositionSizingMethod`, `PositionSizingParameters` (per-method tuning
  plus four independently optional exposure limits), `ExistingExposure` (an open position's
  notional exposure in a caller-normalized reference currency), `PositionSizingContext`,
  `PositionSizingResult` (final quantity or rejection, plus an ordered `LimitingFactors` list for
  explainability).
- Fixed-fractional and volatility sizing reuse `TradeIntent.StopLossPrice` (added stage 22) and
  `TradingPolicy.RiskPerTradePercent` respectively — no duplicated risk-percent configuration.
- The concurrent-position limit only blocks genuinely new symbols; adding to an already-open
  position in the same symbol never counts against it.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage
  delivers the sizing engine as a pure `TradingBot.Domain` component, matching stage 22's scope
  shape; live equity/exposure data wiring is deferred to a future Application-layer caller.
- 25 new Domain tests (`PositionSizingEngineTests`) covering one case per sizing method, one
  failure case per missing-input scenario, exposure-limit capping and headroom-exhausted
  rejection, the new-symbol-vs-existing-symbol concurrent-position distinction, exchange lot-size
  rounding (catching and fixing a real bug: the engine was reporting a rounding explanation even
  when the lot-size step was unrestricted and nothing changed), a recovery test, and a 50-way
  concurrent determinism test. Full solution: 1281 tests passing, 0 warnings, 0 errors.
- ADR 0024 (position sizing and exposure engine).

### Added — Stage 22: Pre-Trade Risk Engine

- `Domain.Risk.PreTradeRiskEngine` — the concrete implementation of the master prompt's "the risk
  engine is final authority for every order" rule. `Evaluate` runs all twelve named checks
  (readiness, freshness, filters, balance, notional, spread, slippage, reward-to-risk, expected net
  edge, duplicate, schedule, volatility) unconditionally on every call, collecting every failure
  rather than stopping at the first — the same discipline `Configuration.TradingPolicy.Validate`
  already used. Drives `TradeIntent`'s own lifecycle (`SubmitForRiskEvaluation` then
  `Approve`/`Reject`), so the intent's append-only transition history is itself the audit trail.
- New `Domain.Risk` types: `PreTradeRiskCheckKind`, `RiskCheckOutcome`, `TradingBlackoutWindow`,
  `TradingSchedule` (permissive-by-default UTC blackout windows), `PreTradeRiskParameters`
  (configurable thresholds with conservative defaults), `PreTradeRiskContext` (the full input
  surface, every optional field failing its owning check closed when absent), and
  `PreTradeRiskEvaluation` (final decision plus all twelve per-check outcomes).
- `RiskRejectionReason` (stage 2) extended with 10 new members (`InvalidOrderParameters` through
  `DataUnavailable`) for check categories that didn't already have a matching reason.
- `TradeIntents.TradeIntent.Create` gains two new optional trailing parameters,
  `stopLossPrice`/`takeProfitPrice` — backward compatible with every existing call site. Four
  directional strategies (`TrendFollowing`, `RangeMeanReversion`, `BreakoutMomentum`, `Scalping`)
  now pass their already-computed stop/target through; `DollarCostAveragingStrategy` gains
  `StopLossPercent`/`TakeProfitPercent` parameters (fixed, per-rung, non-reactive — does not reopen
  the anti-martingale guarantee from ADR 0022) so its intents carry a real risk boundary too.
- The risk engine independently recomputes expected net edge from the intent's own stop/target and
  its own cost model (measured spread plus twice the account's taker commission) rather than
  trusting a strategy's self-reported figure — "final authority" means the engine's own math gates
  the trade.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage delivers
  the decision engine as a pure `TradingBot.Domain` component; live-data wiring into the engine is
  deferred to the Application-layer evaluation service a future stage builds around it.
- 40 new Domain tests (`PreTradeRiskEngineTests`, `TradingScheduleTests`) covering the normal
  all-pass path, an exact reward-to-risk boundary, one failure test per check category, duplicate
  position/intent detection, schedule blackout windows, volatility regime gradations, TradeIntent
  lifecycle integration (including a rejection-then-manual-override-attempt recovery test and a
  double-evaluation fail-closed test), and a 50-way concurrent evaluation test. Full solution: 1256
  tests passing, 0 warnings, 0 errors.
- ADR 0023 (pre-trade risk engine).

### Added — Stage 21: Scalping and DCA Strategies, Disabled by Default

- `Domain.Strategies.Scalping.ScalpingStrategy` and `Domain.Strategies.DollarCostAveraging.
  DollarCostAveragingStrategy` — the fourth and fifth concrete `IStrategy` implementations, both
  **disabled by default**: `Evaluate`'s very first check is a required-off `Boolean` parameter
  (`EnableScalping`/`EnableDca`) that must be explicitly set to `true` before any other logic runs,
  reusing stage 17's existing parameter-schema-with-defaults mechanism rather than adding new
  manifest-level machinery.
- `ScalpingStrategy`: bounded, short-horizon RSI mean reversion gated by latency (max data age),
  data quality (`MarketRegime.Abnormal` veto), real cost (`Microstructure.SpreadCalculator` on the
  new order-book context, not an assumed basis-points figure), liquidity (top-of-book volume), and
  a tight ATR-bounded stop/target with position size hard-capped regardless of the requested
  quantity.
- `DollarCostAveragingStrategy`: a planned, fixed-interval/fixed-quantity accumulation schedule
  derived purely from candle count (`candles.Count % IntervalBars`), capped by `MaxPlannedEntries`.
  Anti-martingale is structural, not just tested — `StrategyContext` carries no position/fill/P&L
  data anywhere, so there is no information from which the strategy could compute a loss-reactive,
  escalating size in the first place.
- `Domain.Strategies.StrategyContext` gains two new optional fields, `Bids`/`Asks`
  (`MarketData.OrderBookLevel` snapshots) — the third additive, backward-compatible extension since
  stage 17; the full existing suite was re-run unchanged before adding new tests.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes.
- 27 new Domain tests across 4 test files, including explicit "disabled by default with no
  override" tests for both strategies and a direct anti-martingale assertion comparing two DCA
  rungs' quantities for exact equality. Full solution: 1217 tests passing, 0 warnings, 0 errors.
- ADR 0022 (scalping and DCA strategies, disabled by default).

### Added — Stage 20: Breakout and Momentum Strategies

- `Domain.Strategies.BreakoutMomentum`: `BreakoutMomentumStrategy` — the third concrete
  `IStrategy`, trying three entry triggers in priority order (Retest, then Breakout, then
  Momentum) behind shared gates: regime eligibility (`MarketRegime.Breakout`/`Trending`, minimum
  confidence), compression (`Indicators.DonchianChannel` width measured over a window prior to the
  recent move, at or below a configurable ATR multiple), volume (latest bar vs. a recent average),
  and relative strength (`Indicators.RelativeStrengthIndex` confirming direction). False-breakout
  control and setup expiry are both answered by one careful re-derivation of whether a
  `PriceAction.BreakoutDetector` breakout's confirmation window has genuinely elapsed within the
  given series — never trusting `IsConfirmed` at face value for a breakout too recent to have been
  properly tested. `BreakoutMomentumTradePlan` captures the per-trade plan, folded into the
  resulting `TradeIntent`'s rationale.
- No changes to `StrategyContext` or any other stage 12-19 type.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes.
- 16 new Domain tests across 2 test files, including hand-derived candle fixtures for all three
  trigger types (with the breakout-confirmation bar-index arithmetic worked out by hand before
  writing the fixtures) and a genuine sign-then-lifecycle integration test. Full solution: 1190
  tests passing, 0 warnings, 0 errors.
- ADR 0021 (breakout and momentum strategies).

### Added — Stage 19: Range Mean Reversion Strategy

- `Domain.Strategies.RangeMeanReversion`: `RangeMeanReversionStrategy` — the second concrete
  `IStrategy`, trading the opposite regime from stage 18's trend follower. Proposes a trade only if
  every gate passes: regime eligibility (`MarketRegime.Ranging`, minimum confidence), a
  trending-market safeguard independent of the regime check itself (any confirmed
  `PriceAction.BreakOfStructureDetector` break in either direction within a recent-bars window
  vetoes the trade, compensating for the regime classifier's own deliberate hysteresis lag), range
  validation (`SwingPointDetector`/`SupportResistanceDetector`-derived support/resistance, at least
  `MinimumRangeWidthAtrMultiple` ATRs wide, current price inside it), oscillator confirmation
  (`RelativeStrengthIndex` oversold near support or overbought near resistance, within
  `ProximityAtrMultiplier` ATRs of the boundary), and expected net edge (reward to the opposite
  boundary, net of an assumed round-trip cost, clearing a configurable minimum reward-to-risk
  ratio). `RangeMeanReversionTradePlan` captures the per-trade plan, folded into the resulting
  `TradeIntent`'s rationale.
- No changes to `StrategyContext` or any other stage 12-18 type — this strategy needed only what
  was already available.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes.
- 14 new Domain tests across 2 test files, including hand-derived oscillating candle fixtures
  (RSI/ATR computed by hand, buy/sell cases confirmed as exact mirror images by construction) and a
  genuine sign-then-lifecycle integration test. Full solution: 1174 tests passing, 0 warnings, 0
  errors.
- ADR 0020 (range mean reversion strategy).

### Added — Stage 18: Trend Following Strategy

- `Domain.Strategies.TrendFollowing`: `TrendFollowingStrategy` — the first concrete `IStrategy`
  implementation, evaluating pullback and continuation entries as two triggers within one strategy
  (both share identical regime/multi-timeframe/risk gates). Proposes a trade only if all four
  independent checks pass: regime eligibility (`MarketRegime.Trending`, clear direction, minimum
  confidence), multi-timeframe confirmation (a higher-timeframe directional read agreeing with the
  regime), an entry trigger (EMA pullback-and-resume, or a `PriceAction.BreakOfStructureDetector`-
  confirmed continuation break), and expected net edge (an ATR-based stop/target's reward, net of
  an assumed round-trip cost, clearing a configurable minimum reward-to-risk ratio). Any failed
  gate returns no proposal. `TrendFollowingTradePlan` captures the per-trade lifecycle plan
  (entry/stop/target/cost/edge/R:R), folded into the resulting `TradeIntent`'s rationale.
- `Domain.Strategies.StrategyContext` (stage 17) gains a new optional `HigherTimeframeCandles`
  field — an additive, backward-compatible trailing parameter; the full stage-17 test suite was
  re-run unchanged to confirm compatibility before adding new tests.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — no runtime host
  assembling a live `StrategyContext` exists yet.
- 15 new Domain tests across 2 test files, including hand-derived pullback/continuation candle
  fixtures and a genuine sign-then-lifecycle integration test (`StrategyManifestSigner` → `StrategyInstance`
  Register/Validate/Activate). Full solution: 1160 tests passing, 0 warnings, 0 errors.
- ADR 0019 (trend following strategy).

### Added — Stage 17: Strategy Plugin Framework

- `Domain.Strategies`: `IStrategy` (the plugin contract — reads a read-only `StrategyContext`,
  returns only `TradeIntent`s) and `StrategyContext` (composed entirely of other Domain types:
  candles, signal readings, composite score, regime classification); `StrategyManifest` (signed
  identity/schema/compatibility declaration, with a canonical length-prefixed signable-content
  encoding matching `Audit.AuditChainHasher`'s technique) plus `StrategyManifestSigner`/
  `StrategyManifestVerifier` (real ECDSA/SHA-256 signing and verification — the trusted-signer
  certificate list and rotation process remain stage 35's explicit scope per ADR 0002);
  `StrategyLifecycleState`/`StrategyInstance` (a `StateMachineEntity`-based lifecycle: Registered
  → Validated/Rejected → Active ⇄ Paused → Stopped); `StrategyParameterType`/
  `StrategyParameterDefinition`/`StrategyParameterValidationResult`/`StrategyParameterValidator`
  (collects every violation, matching `TradingPolicy.Validate`'s stage-03 precedent)/
  `StrategyParameterReader`; `StrategyCompatibility` (BCL `Version`-based platform/symbol
  compatibility, matching the existing `processVersion` convention).
- `TradingBot.ArchitectureTests`: new `StrategyPluginSandboxTests` explicitly proving
  `Domain.Strategies` has no dependency path to Infrastructure/Persistence/Contracts/Service/
  Desktop or to `System.Net.Http`/`System.Net.WebSockets`/`System.Net.Sockets` — since
  `TradingBot.Domain` itself has zero project references, this makes direct exchange access
  structurally impossible for any strategy plugin compiled against this contract, not merely
  disallowed by convention.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — no dynamic plugin
  loader (assembly loading from a plugins folder) exists yet; that is left for a future stage.
- 67 new Domain tests across 8 test files plus 2 new architecture tests, including a genuine
  ECDSA sign-then-verify round trip, a tampered-manifest-with-original-signature rejection case,
  and full lifecycle transition coverage. Full solution: 1145 tests passing, 0 warnings, 0 errors.
- ADR 0018 (strategy plugin framework).

### Added — Stage 16: Market Regime Classifier

- `Domain.Regime`: `MarketRegime` (Trending, Ranging, Breakout, Volatile, Uncertain, Abnormal),
  `MarketRegimeEvidence` (a decoupled snapshot of ADX/+DI/-DI, an ATR ratio, confirmed-breakout
  state, range containment, data quality, and an abnormal-bar flag — reuses `PriceAction.
  BreakoutDirection` and `Microstructure.DataQualityLevel` directly), `MarketRegimeClassification`,
  `MarketRegimeClassifier` (a pure, fixed-priority decision tree — Abnormal checked first per the
  fail-closed rule, then Breakout, Trending, Volatile, Ranging, Uncertain — with linear-clamp
  confidence scaling matching stage 15's normalization technique), and `MarketRegimeTracker` (a
  lock-protected, N-consecutive-confirmation hysteresis wrapper preventing regime flip-flopping
  near a threshold, the first stateful pure-Domain addition since stage 11's `CandleSeries`).
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes.
- 40 new Domain tests across 3 test files, including hysteresis tests (held-off switching,
  pending-counter reset on reversion, restart on a differing mid-count candidate) and a
  concurrency test on `MarketRegimeTracker`. Full solution: 1076 tests passing, 0 warnings, 0
  errors.
- ADR 0017 (market regime classifier).

### Added — Stage 15: Signal Registry and Composite Scoring

- `Domain.Signals` additions (extending, not modifying, stage 02's `Signal`): `SignalCategory`,
  `SignalSourceId` (the typed catalog key `Signal.SourceName`'s doc comment deferred to this
  stage), `SignalSourceDefinition`, and `SignalRegistry` (a lock-protected, extensible catalog of
  registered signal sources — an unregistered source is excluded from composite scoring, not
  silently trusted); `SignalReading` (the normalized shape any indicator/pattern/microstructure
  output maps into: score in [-1,1], confidence, observation time, rationale, and an explicit
  `WithInvalidation` lifecycle independent of age-based staleness); `SignalFreshnessEvaluator`;
  `SignalNormalization` (`NormalizeFromRange` for bounded oscillators, `NormalizeSigned` for
  unbounded signed values); `SignalWeightProfile` (configurable per-source weight overrides,
  falling back to each source's registered default); and `SignalContribution`/`CompositeScore`/
  `CompositeScoreCalculator` — a confidence-and-weight-weighted composite score that is always
  producible (never `null`) and fully explainable via a per-reading included/excluded breakdown.
- `Domain.Signals.Signal` (stage 02) is unchanged — no consumer stage exists yet to wire this
  layer into; a future strategy-framework stage registers each family's `SignalSourceDefinition`
  and feeds readings through the new scorer.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes.
- 63 new Domain tests across 8 test files, including a concurrency test (100 concurrent
  registrations of distinct source IDs) and hand-verified exact-value tests for normalization and
  weighted composite scoring. Full solution: 1036 tests passing, 0 warnings, 0 errors.
- ADR 0016 (signal registry and composite scoring).

### Added — Stage 14: Order Book Liquidity and Microstructure Signals

- `Domain.Microstructure`: a pure, I/O-free library operating on `OrderBookLevel` snapshots (as
  returned by `MarketData.OrderBook.Bids`/`Asks`) and `NormalizedTrade` windows —
  `SpreadCalculator` (absolute and basis-point spread), `DepthImbalanceCalculator` (bid/ask volume
  imbalance), `OrderBookSlopeCalculator` (least-squares cumulative-depth-vs-distance fit per side),
  `TradeFlowImbalanceCalculator` (volume-weighted buy/sell pressure), `AggressorRatioCalculator`
  (trade-count-based buyer/seller aggression, deliberately distinct from trade-flow imbalance),
  `OrderBookWallDetector` (relative-outlier size heuristic, works unmodified across symbols at any
  liquidity scale), `LiquidityConcentrationCalculator` (Herfindahl-Hirschman Index per side),
  `SlippageEstimator` (book-walking market-order price-impact estimate, reports only what was
  actually fillable), and `MicrostructureDataQualityAssessor` (fail-closed confidence grading:
  Invalid for an empty side or a crossed book, Medium/Low for staleness and thin depth).
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — purely a
  Domain-layer computation library, same scope shape as stages 12 and 13.
- 45 new Domain tests across 9 test files, including hand-verified exact-value tests for spread,
  depth imbalance, a perfectly linear order-book-slope fixture, liquidity concentration, and
  slippage estimation. Full solution: 973 tests passing, 0 warnings, 0 errors.
- ADR 0015 (order book liquidity and microstructure signals).

### Added — Stage 13: Price Action Pattern and Structure Engine

- `Domain.PriceAction`: a pure, I/O-free price-action library operating on `Domain.Candles.Candle`
  series (and, for divergence, an `Indicators.IndicatorPoint` oscillator series) —
  `SwingPointDetector` (fractal swing highs/lows, the shared foundation for everything else in this
  namespace), `SupportResistanceDetector` (clusters nearby swings into support/resistance levels
  with a touch-count strength proxy), `BreakOfStructureDetector` (bullish/bearish break of
  structure, explicitly confirmation-lag-aware to avoid look-ahead bias — see ADR 0014),
  `ChannelDetector` (least-squares parallel trendline fitting), `CandlestickPatternDetector`
  (Doji, Hammer/HangingMan, InvertedHammer/ShootingStar, Engulfing pair, Harami pair, Morning/
  Evening Star — the Hammer/HangingMan and InvertedHammer/ShootingStar pairs use real prior-trend
  context to disambiguate two geometrically identical shapes), `ChartPatternDetector` (Double Top/
  Bottom, Head & Shoulders/Inverse, with neckline-break confirmation tracked separately from shape
  detection), `DivergenceDetector` (regular/hidden bullish/bearish divergence between price swings
  and an oscillator), and `BreakoutDetector` (confirmed vs. false-breakout classification against
  any caller-supplied level).
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — purely a
  Domain-layer computation library, same scope shape as stage 12.
- 62 new Domain tests across 8 test files, including a dedicated regression test proving
  `BreakOfStructureDetector` never uses a swing level before its confirmation index (the look-ahead
  bias this stage's design was built around avoiding) and hand-verified exact-value tests for
  support/resistance clustering and channel-fitting. Full solution: 928 tests passing, 0 warnings,
  0 errors.
- ADR 0014 (price action pattern and structure engine).

### Added — Stage 12: Technical Indicator Library

- `Domain.Indicators`: a pure, I/O-free technical indicator library operating on
  `Domain.Candles.Candle` series — `SimpleMovingAverage`, `ExponentialMovingAverage`,
  `RelativeStrengthIndex`, `AverageTrueRange`, `MovingAverageConvergenceDivergence`,
  `AverageDirectionalIndex`, `BollingerBands`, `KeltnerChannel`, `DonchianChannel`,
  `IchimokuCloud`, and `VolumeWeightedAveragePrice`, plus shared primitives `IndicatorPoint`,
  `PriceSeries` (close/typical-price/true-range transforms), and `WilderSmoothing`. Every
  calculator emits only fully-formed rows — no nullable-padded warm-up output — matching this
  platform's fail-closed philosophy from stage 11.
- `Domain.Primitives.Guard` gained an `int` overload of `AgainstNegativeOrZero`, used for every
  calculator's period validation.
- No Application/Infrastructure/Persistence/Contracts/Service/Desktop changes — this stage is
  purely a Domain-layer computation library with no ports, no DI wiring, and no database
  migrations; strategies (stage 22+) will call these calculators directly.
- 88 new Domain tests, including hand-verified exact numeric assertions using periods/inputs
  chosen to keep the underlying decimal arithmetic exact (no repeating fractions). Full solution:
  866 tests passing, 0 warnings, 0 errors.
- ADR 0013 (technical indicator library).

### Added — Stage 11: Market Data Normalization and Candle Engine

- `Domain.Candles`: `Candle` (this platform's own OHLCV aggregate, deliberately distinct from
  `MarketData.KlineEvent`'s raw Binance wire representation), `CandleSeries` (mutable,
  lock-protected — mirrors `OrderBook`'s concurrency pattern — with epoch-aligned bucketing,
  bounded retention, strict trade-ordering enforcement, and REST-warm-up seeding),
  `CandleApplyResult`, `SymbolQuarantineState` (reuses stage 04's `OwnerReauthenticationChallenge`
  "N consecutive failures locks out, never auto-clears" shape for market-data quality), and
  `OutOfOrderTradeException`.
- `Domain.MarketData` addition: `NormalizedTrade`; `KlineInterval` gained
  `TryGetFixedDuration(out TimeSpan)`, explicitly returning `false` for month intervals rather than
  approximating a 30-day bucket.
- `Application.MarketData`: `IKlineHistoryClient` port, `TradeNormalizer` (maps `TradeEvent`/
  `AggregateTradeEvent` to `NormalizedTrade`, `null` for other event kinds), `CandleUpdate`,
  `CandleEngineOptions`, and `CandleEngine` — orchestrates per-symbol, multi-timeframe candle
  building end to end: REST warm-up (non-fatal on failure), a drop-oldest bounded-channel buffer so
  a slow consumer can never stall the upstream WebSocket read loop, strict ordering validation, and
  fail-closed symbol quarantine after repeated data-quality failures. Subscribes only to
  `MarketDataStreamKind.AggregateTrade` to avoid double-counting fills across streams.
- `TradingBot.Application.csproj` references `Microsoft.Extensions.Logging.Abstractions` for the
  first time (previously Infrastructure-only), needed by `CandleEngine`'s structured logging.
- `Infrastructure.Binance`: `BinanceKlineHistoryClient` (implements `IKlineHistoryClient` against
  `GET /api/v3/klines`, parsing the positional array-of-arrays response the same way stage 9 parsed
  depth levels).
- `Service/Program.cs` registers `IKlineHistoryClient`/`CandleEngineOptions`/`CandleEngine`; nothing
  auto-subscribes at startup, matching the existing "registered but dormant until called" pattern.
- 47 new Domain tests, 12 new Application tests, 5 new Infrastructure tests. Full solution: 778
  tests passing, 0 warnings, 0 errors.
- ADR 0012 (market data normalization and candle engine).

### Added — Stage 10: Binance Private Account and User Data

- `Domain.Account`: `AccountBalance`, `AccountPermissions` (the exchange-*verified* permission
  facts, distinct from stage 04's `SecretDescriptor.DeclaredPermissions`), `AccountSnapshot`,
  `ExchangeOrderStatus`/`ExchangeOrderType` (open, exchange-reported vocabulary — wider than
  `Orders.OrderType`, which stays narrow for this platform's own order construction),
  `OrderRecord`, `TradeRecord`, and a sealed `UserDataEvent` hierarchy (`AccountUpdateEvent`,
  `OrderUpdateEvent`, `BalanceUpdateEvent`).
- `Application.Account`: `IAccountClient`/`IUserDataStreamClient` ports (read-only — no order
  placement/cancellation exists on either), `UserDataEventDeduplicator` (structural-equality-based,
  since user-data events carry no sequence number to detect a gap with), and
  `AccountCredentialsNotConfiguredException`.
- `Infrastructure.Binance`: `BinanceRequestSigner` (HMAC-SHA256 request signing),
  `BinanceApiCredentialReader` (vault key convention, reusing stage 04's `ISecretVault`),
  `BinanceAccountClient` (signed `GET /api/v3/account`, `/openOrders`, `/allOrders`, `/myTrades`,
  reusing stage 08's `ResilientHttpRequestExecutor` unchanged), `BinanceUserDataMessageParser`
  (internal, deterministically unit tested per event kind), `BinanceUserDataStreamClient`
  (listen-key lifecycle: obtain, keepalive every `ListenKeyKeepAliveInterval`, fresh key on every
  reconnect), and `AccountPermissionReadinessCheck` — the first point this platform verifies,
  against the real exchange, that a vaulted API key has no withdrawal permission, reporting
  **Unhealthy** (the strongest signal available) if it ever does.
- `Service/Program.cs` registers `ISecretVault`/`DpapiSecretVault` (stage 04's vault, wired to a
  Service-side consumer for the first time) plus the new account/user-data ports and readiness
  check; nothing places an order or subscribes to a live stream automatically.
- **No real-network tests against Binance's private/signed endpoints** — a deliberate, documented
  scope boundary: this environment has no real API credentials and entering financial-account
  secrets into an automated session isn't something this platform's operating rules permit.
  Coverage instead comes from the signing algorithm cross-checked against an independently
  computed HMAC-SHA256 digest, DTO mapping/signed-request-construction tests against a scripted
  `FakeHttpMessageHandler` with realistic Binance response shapes, and deterministic message-parser
  tests per user-data event kind.
- 52 new Domain tests, 7 new Application tests, 33 new Infrastructure tests. Full solution: 716
  tests passing, 0 warnings, 0 errors.
- ADR 0011 (Binance private account and user data), including a real `System.Text.Json`
  property-name collision caught by the very first fixture-based test run: a computed convenience
  property collided with its own backing wire field under the `Web` naming policy, fixed with
  `[JsonIgnore]`.

Manually verified: the built Service starts cleanly with the new registrations, and its real IPC
health response now includes `AccountPermissions: Degraded, "Binance API credentials are not
configured yet"` — the correct, fail-safe behavior with no credentials present, rather than a
crash or a false Healthy/Unhealthy reading.

### Added — Stage 09: Binance Public WebSocket Market Data

- `Domain.MarketData`: sealed `MarketDataEvent` hierarchy (`TradeEvent`, `AggregateTradeEvent`,
  `TickerEvent`, `KlineEvent`, `BookTickerEvent`, `DepthUpdateEvent`), `MarketDataStreamKind`,
  `KlineInterval`, `OrderBookLevel`/`OrderBookSnapshot`, and `OrderBook` — a locally maintained,
  continuously reconciled order book implementing Binance's documented snapshot+diff
  synchronization procedure, including gap detection (`OrderBookGapDetectedException`).
- `Application.MarketData`: `IMarketDataStreamClient`/`IDepthSnapshotClient` ports,
  `OrderBookSynchronizer` (orchestrates snapshot fetch, buffered-event replay via the WebSocket
  client's own channel backpressure, and automatic re-synchronization on any gap — including a
  reconnect, which is handled by the identical code path since it produces the same sequence
  discontinuity a gap does, with no separate "reconnected" signal needed).
- `Infrastructure.Binance`: `BinanceMarketDataWebSocketClient` (combined-stream WebSocket
  connection covering trade/aggTrade/ticker/kline/bookTicker/depth, unbounded reconnect with
  shared exponential backoff), `BinanceMarketDataMessageParser` (internal, deterministically unit
  tested per stream kind — stream *kind* is read from the envelope's `stream` name, not the
  payload's `"e"` field, since bookTicker's payload carries no `"e"` at all),
  `BinanceDepthSnapshotClient` (`GET /api/v3/depth`, reusing stage 08's resilient executor).
  `ExponentialBackoffCalculator` extracted from stage 08's `ResilientHttpRequestExecutor` and
  shared with the new WebSocket reconnect logic. `BinanceRestClientOptions` gained
  `WebSocketBaseUrl`.
- `Service/Program.cs` registers the new market-data ports in DI, ready for later stages (market
  data normalization, strategies) to consume; nothing subscribes to a live stream automatically —
  a connection opens only once a caller enumerates `SubscribeAsync`.
- 66 new Domain tests, ~23 new Infrastructure tests: deterministic unit tests for every stream
  kind's field mapping (hand-crafted payloads, no live dependency), reconnect-loop behavior
  against a deliberately unreachable endpoint, and real-network integration tests against the live
  Binance WebSocket and REST depth-snapshot endpoints — including an end-to-end test that
  reconciles a real REST snapshot against real live diff-stream sequence numbers across five
  consecutive updates with no gap. Full solution: 624 tests passing, 0 warnings, 0 errors.
- ADR 0010 (Binance public WebSocket market data), including an environment-specific test-timing
  bug found and fixed: a refused WebSocket connection takes ~2 seconds to fail in this sandbox
  (not an instant TCP RST), which the original reconnect test's 2-second window didn't allow for.

Manually verified: the built Service still starts cleanly and answers real IPC health queries
correctly with the new market-data registrations present. Real end-to-end verification came from
the integration test suite itself — a real REST snapshot reconciled against real live BTC/USDT
diff-stream sequence numbers, staying internally consistent across several consecutive updates.

### Added — Stage 08: Binance Public REST Integration

- `Domain.Exchange`: `SymbolTradingStatus`, `PriceFilter`, `LotSizeFilter`, `NotionalFilter`,
  `ExchangeSymbolInfo`, `RateLimitRule`, `ExchangeInformation`, `ExchangeTimeSample`,
  `RateLimitHeaderReading`, `RateLimitUsageSnapshot` — validated value types for Binance's public
  market/exchange metadata, with symbol status and rate-limit vocabulary kept as validated strings
  (not closed enums) so an exchange-introduced value is still reported faithfully.
- `Application.Exchange`: `IExchangeTimeClient`/`IExchangeInfoClient` ports,
  `ExchangeRequestException`/`ExchangeRateLimitExceededException`, `RateLimitUsageTracker`.
- `Infrastructure.Binance`: `BinanceRestClientOptions`, `ResilientHttpRequestExecutor`
  (hand-rolled bounded retry/backoff with jitter, honoring `Retry-After` and Binance's HTTP
  429/418 rate-limit signals distinctly from generic 5xx errors — every attempt is capped, never
  retries forever), `BinanceExchangeTimeClient` (`GET /api/v3/time`, NTP-style midpoint drift
  estimation), `BinanceExchangeInfoClient` (`GET /api/v3/exchangeInfo`, filters parsed by
  `filterType` so an unrecognized/evolved filter — or an unmappable symbol — is skipped rather
  than failing the whole response), `ExchangeClockDriftReadinessCheck` (plugs into stage 07's
  `IReadinessCheck` framework, giving the Operational Safety Policy's "clock drift" pause/halt
  trigger a real data source for the first time).
- `Service/Program.cs` wires a dedicated `HttpClient`, the resilient executor, both Binance
  clients, and the clock-drift readiness check into DI alongside stage 07's other readiness
  checks.
- 61 new Domain tests, 30 new Infrastructure tests — unit tests against a fake
  `HttpMessageHandler` for retry/backoff/rate-limit/cancellation/transport-failure behavior, plus
  real-network integration tests against the live public Binance API (no API key, no trading
  risk) for both endpoints. Full solution: 535 tests passing, 0 warnings, 0 errors.
- ADR 0009 (Binance public REST integration), including a real bug the live-API integration test
  caught: at least one production `exchangeInfo` symbol has a non-alphanumeric name that broke
  the platform's `Symbol`/`Asset` validation, fixed by skipping-and-logging unmappable symbols
  per-entry instead of failing the entire ~2000-symbol response.

Manually verified end to end: the built Service's health IPC response now includes a working
`ExchangeClockDrift` readiness check reporting a real, Healthy ~190ms drift measured against the
live Binance server, alongside the existing Database/DiskSpace checks from stage 07.

### Added — Stage 07: Logging, Health, and Diagnostics

- Structured logging via Serilog, wired in `TradingBot.Service.Program.cs`: console sink
  (human-readable), rolling daily JSON file sink under `%LOCALAPPDATA%\TradingBot\logs`, and a
  Windows Event Log sink (Warning+) that gracefully falls back to file/console-only if the
  process isn't elevated and the event source doesn't already exist yet.
- `Infrastructure.Diagnostics.Logging.RedactingEnricher` + `SensitiveDataRedactor`: name-based
  (not value-shape-based, to avoid false positives on the audit chain's own hash fields)
  redaction of any log property that looks like it could hold a credential, running before every
  sink so it happens in exactly one place.
- `Domain.Primitives.CorrelationId`, `Application.Diagnostics.ICorrelationIdAccessor` /
  `Infrastructure.Diagnostics.AsyncLocalCorrelationIdAccessor`, and
  `Infrastructure.Diagnostics.Logging.CorrelationIdEnricher`: an `AsyncLocal`-backed ambient
  scope tagging every log line with a correlation ID. `Worker` pushes one per bot-state
  transition; `IpcHealthHostedService` pushes the client-supplied ID from
  `HealthStatusRequest.CorrelationId` and echoes it back on `HealthStatusResponse.CorrelationId`.
- `Domain.Diagnostics`: `ReadinessStatus`/`ReadinessCheckResult`/`ReadinessReport`,
  `LivenessStatus`, `ResourceSnapshot`, `DiagnosticsManifest`.
  `Application.Diagnostics.ReadinessService` aggregates `IReadinessCheck` implementations
  (`Persistence.Diagnostics.DatabaseReadinessCheck`,
  `Infrastructure.Diagnostics.DiskSpaceReadinessCheck`) into one report, converting any check
  that throws into an Unhealthy result rather than propagating.
  `Application.Diagnostics.HeartbeatTracker` (fed by `Worker`'s heartbeat loop) answers liveness
  queries independently of the bot state machine. `HealthStatusResponse` now reports `IsLive`,
  `IsReady`, and per-check `ReadinessChecks` alongside the existing `IsHealthy`.
- `Infrastructure.Diagnostics.ProcessResourceMonitor`: CPU usage (average since process start,
  from a single synchronous read — no background sampling loop), working-set memory, and
  disk free/total space. `Worker` samples every 30th heartbeat tick and caches the result in
  `Application.Diagnostics.ResourceSnapshotTracker`; `HealthStatusResponse` reports
  `CpuUsagePercent`/`WorkingSetBytes`/`DiskFreeBytes`/`DiskTotalBytes`.
- `Application.Diagnostics.DiagnosticsManifestBuilder` +
  `Infrastructure.Diagnostics.DiagnosticsBundleWriter`: composes readiness, liveness, resource
  usage, recent startup-marker history (`IStartupMarkerRepository.GetRecentAsync`, new this
  stage), and recent audit entries into a `manifest.json`, zipped together with the current log
  files, into a single archive an operator can hand to support — built and fully tested, not yet
  wired to a Desktop-triggered export (deferred to stage 33's command/control surface per ADR
  0006's existing IPC-scope boundary).
- `MainViewModel`/`MainWindow.xaml` (Desktop) bind the new health fields (Live, Ready, CPU usage,
  working set, disk free), extending stage 05's minimal health display.
- 40 new Domain tests, 18 new Application tests, 35 new Infrastructure tests, 6 new/updated
  Persistence tests, plus updated Contracts/Desktop test fixtures for the extended IPC DTOs. Full
  solution: 444 tests passing, 0 warnings, 0 errors.
- ADR 0008 (logging, health, and diagnostics), including a direct-clock-read bug caught in
  `ProcessResourceMonitor` (the same class of bug ADR 0006 fixed once already for
  `IpcHealthHostedService`'s uptime) and a record-equality trap in an existing IPC round-trip test
  once `HealthStatusResponse` grew a list-typed property.

Manually verified end to end: the built Service emits structured JSON logs to file and
human-readable logs to console; correctly falls back off the Windows Event Log sink when not
running elevated; answers a real IPC health query with a correctly echoed correlation ID,
`IsLive: true`, `IsReady: true`, two Healthy readiness checks with real free-disk-space figures,
and non-zero CPU/working-set readings; and logs a structured resource snapshot roughly every 30
seconds.

### Added — Stage 06: Persistence, Audit, and Migrations

- `TradingBot.Persistence` (new project): `TradingBotDbContext` (EF Core + SQLite),
  `TradingBotDbContextFactory` (implements both `IDbContextFactory<TradingBotDbContext>` for
  runtime use and `IDesignTimeDbContextFactory<TradingBotDbContext>` for `dotnet ef` tooling),
  `Options/PersistenceOptions`, and the `InitialCreate` migration (`AuditLogEntries`,
  `StartupMarkers` tables).
- `TradingBot.Domain.Audit`: `AuditEntry` (immutable, no `init` accessors — tamper evidence would
  be pointless if the type itself allowed silent mutation), `AuditChainHasher` (SHA-256 hash
  chaining with length-prefixed field encoding), `AuditChainVerification`. `IAuditLogRepository`
  (`TradingBot.Application.Persistence`) and its SQLite-backed `AuditLogRepository`
  implementation — append is transactional (read-tail, link, insert) so a losing concurrent
  append fails safely (`DbUpdateException`) instead of corrupting the chain.
- `IStartupMarkerRepository` and its SQLite-backed `StartupMarkerRepository`, replacing stage 05's
  file-based `StartupMarkerStore` outright. `StartupMarker` gained an `Id` (`Guid`) so the
  startup-time row can be unambiguously updated at clean shutdown.
- `TradingBot.Persistence.Backup.SqliteBackupService`: `BackupAsync` (SQLite `VACUUM INTO` for a
  consistent point-in-time snapshot) and `VerifyBackupIntegrityAsync` (reopens the backup
  independently, runs `PRAGMA integrity_check`, then verifies its audit chain) — a backup is only
  trusted once it has actually been reopened and checked, not merely written.
- `TradingBot.Service.Program.cs` now runs `Database.MigrateAsync()` before any hosted service
  starts and wires the SQLite-backed repositories; `Worker` appends a `BotStateTransition` audit
  entry on every bot lifecycle transition and uses `IStartupMarkerRepository.UpdateAsync` for the
  clean-shutdown marker.
- 23 new Domain tests (`AuditChainHasherTests`, `AuditEntryTests`) and 21 new Persistence
  integration tests against real SQLite temp-file databases, plus 3 new `StartupMarkerTests` for
  the new `Id` field. Full solution: 345 tests passing, 0 warnings, 0 errors.
- ADR 0007 (persistence, audit, and migrations), including four real bugs found and fixed via
  test-driven development: a SHA-256 hash collision in the audit chain encoding (a genuine
  tamper-evidence weakness caught by a dedicated boundary test), an unsupported SQLite `ORDER BY
  DateTimeOffset` translation, SQLite connection-pool file locks blocking test cleanup on Windows,
  and `PRAGMA integrity_check` throwing instead of returning a result string for a non-SQLite
  file.

### Added — Stage 05: Windows Service and Desktop IPC

- `TradingBot.Contracts` retargeted to `net10.0-windows` (both consumers already were) and
  expanded from DTOs-only to a shared IPC library: `Ipc/IpcFraming` (length-prefixed JSON
  framing), `Ipc/HealthIpcClient`/`Ipc/HealthIpcServer` (named-pipe transport with an
  OS-enforced, current-user-only ACL), `Ipc/IHealthIpcClient` (testable abstraction),
  `Ipc/HealthStatusRequest`/`HealthStatusResponse`, and `Process/SingleInstanceGuard` (shared by
  both Service and Desktop entry points).
- `TradingBot.Domain.Bot.StartupMarker`: a "dirty at startup, clean only at graceful shutdown"
  crash-detection marker, plus `TradingBot.Infrastructure.Diagnostics.StartupMarkerStore`
  (JSON file persistence, same DTO-mapping convention as the configuration
  importer/exporter and the DPAPI vault).
- `TradingBot.Service.Worker` now drives `BotStateMachine` through its real lifecycle
  (Initializing → Running → ShuttingDown → Stopped) and persists the clean-shutdown marker;
  `IpcHealthHostedService` hosts the health IPC server and answers each request from the live,
  shared `BotStateMachine` state. `Program.cs` wires single-instance enforcement (fails fast,
  before any hosting/DI work), startup-marker load/save, and `AddWindowsService()` for future
  Windows Service installability (stage 40).
- `TradingBot.Desktop`: a minimal MVVM shell (`Mvvm/ObservableObject`, `Mvvm/RelayCommand`,
  `ViewModels/MainViewModel`) that connects to the Service over IPC and displays connection
  status, bot state, health, and unclean-shutdown recovery — proving the IPC channel works end
  to end, ahead of the full dashboard (stage 31/32). `App.xaml.cs` enforces single-instance and
  manually constructs `MainWindow` (no `StartupUri`) so a duplicate launch never shows a window.
- Two new test projects, `TradingBot.Contracts.Tests` (16 tests, including real named-pipe
  integration tests) and `TradingBot.Desktop.Tests` (16 tests, view-model logic via a fake IPC
  client), plus 13 more tests in Domain/Infrastructure for `StartupMarker`. 45 new tests total.
- ADR 0006 (Windows Service and Desktop IPC), including three real bugs found and fixed via
  test-driven development and manual end-to-end verification: a pipe disposed mid-handoff, a
  missing `CreateNewInstance` pipe access right blocking a second connection, and a negative
  uptime caused by mixing `DateTimeOffset.UtcNow` with an injected `TimeProvider`.

Manually verified end to end: the built Service starts, rejects a second concurrent launch,
answers a real health query over the named pipe correctly, and — after a forced kill followed by
a restart — correctly reports `RecoveredFromUncleanShutdown: true`.

### Added — Stage 04: Secrets, Identity, and Local Authorization

- `TradingBot.Domain.Security`: `Role` (Viewer/Operator/Owner), `Permission` and
  `RolePermissions` (fixed role→permission matrix with a `DangerousActions` subset),
  `UserIdentity`, `AuthorizationDecision`, `OwnerReauthenticationState`/
  `OwnerReauthenticationChallenge` (explicit state machine: Pending → Verified/Failed/Expired,
  with a 5-attempt lockout), `DeclaredApiPermission`,
  `WithdrawalPermissionProhibitedException`, `SecretDescriptor` (rejects declaring withdrawal
  permission unconditionally), `SecretAuditAction`/`SecretAuditRecord` (structurally cannot
  carry a secret value), `UserRoleAssignmentRecord`.
- `TradingBot.Application.Security`: `ISecretVault`, `IWindowsIdentityProvider`,
  `IOwnerCredentialVerifier` (ports), `AuthorizationService` (combines RBAC + owner
  re-authentication into one decision), `OwnerReauthenticationService`, `UserDirectory`
  (subject→role assignment with append-only audit; unrecognized subjects resolve to no role),
  `CredentialVaultService` (orchestrates the vault with descriptors and audit history).
- `TradingBot.Infrastructure.Security`: `DpapiSecretVault` (Windows DPAPI, `CurrentUser` scope,
  one encrypted file per secret, path-traversal-safe key validation), `WindowsIdentityProvider`,
  `WindowsLogonOwnerCredentialVerifier` (re-validates the supplied secret as the current Windows
  account's real password via the `LogonUser` Win32 API), plus the `NativeMethods`/
  `IWin32LogonInvoker`/`Win32LogonInvoker` P/Invoke seam.
- 74 new tests (30 Domain, 23 Application, 21 Infrastructure — including real DPAPI
  round-trip/path-traversal/concurrency integration tests against the actual Windows profile in
  an isolated temp directory) covering normal, boundary, failure, concurrency, and recovery
  cases.
- ADR 0005 (secrets, identity, and local authorization).

Two real concurrency/correctness bugs were found and fixed while writing this stage's tests: a
missing lock in `OwnerReauthenticationChallenge.RecordFailedAttempt`/`RecordSuccessfulVerification`
(the same class of bug ADR 0003 fixed in stage 02's `Order`/`Position`), and a test-double bug in
`InMemorySecretVault.RetrieveAsync` where a ternary's implicit `byte[]` → `ReadOnlyMemory<byte>`
conversion silently turned "missing key" into "present but empty". See ADR 0005 for details.

### Added — Stage 03: Configuration and Policy Engine

- `TradingBot.Domain.Configuration`: `OperatingMode` (the mandatory Simulation → ... → Capped
  autonomous live progression as an enum), `SafetyCeilings` (immutable, hard-coded, single
  `Default` instance — max risk-per-trade %, max daily loss %, max open positions, max order
  notional, futures always disabled), `TradingPolicy` (strongly typed, versioned, validated
  settings snapshot), `PolicyValidationException`, `ConfigurationVersion`,
  `ConfigurationChangeRecord` (append-only audit entries), `PolicyOverride` (nullable partial
  layer for profile inheritance), and `ModeProfiles` (fixed per-mode override profiles that
  never themselves enable live trading).
- `TradingBot.Application.Configuration.PolicyEngine`: resolves base-default → mode-profile →
  user-override layers into an `EffectivePolicy`, clamping ceiling/cross-field violations
  (`EffectiveSettingSource.ClampedForSafety`) instead of throwing, and maintains a versioned,
  append-only, in-memory change history supporting rollback.
- `EffectiveSetting<T>`/`EffectivePolicy`/`EffectiveSettingSource`: per-field resolved value plus
  which layer supplied it (BaseDefault/ModeProfile/UserOverride/ClampedForSafety), satisfying the
  UI/UX standard's "show effective setting source" requirement structurally.
- `ConfigurationExporter`/`ConfigurationImporter` + `PolicyOverrideDto`: secret-free JSON
  import/export of the operator override layer, with unknown JSON fields rejected outright
  (`JsonUnmappedMemberHandling.Disallow`) and a `SecretFreeGuard` reflection check run before
  every export.
- 68 new tests (46 Domain, 22 Application) covering normal, boundary, failure, concurrency
  (`ConcurrentApplyUserOverride_EveryChangeGetsAUniqueSequentialVersion`), and recovery
  (`Rollback_ToEarlierVersion_RestoresItsPolicyAsANewVersion`) cases.
- ADR 0004 (configuration and policy engine).

Live trading requires two independent conditions simultaneously: `OperatingMode` must be
`LiveManual`/`LiveAutonomous`, and a separate, explicit user override must set
`LiveTradingEnabled = true`. Neither alone is sufficient, and futures trading cannot be enabled
by any combination of settings in this build.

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
