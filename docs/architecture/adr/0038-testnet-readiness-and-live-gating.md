# ADR 0038: Testnet Readiness and Live Gating

## Status

Accepted

## Context

Stage 37's objective — "Implement readiness report, Testnet soak, shadow gate, time-limited
machine-bound unlock, manual micro-size phase and automatic revocation" — sits at the top of the
mandatory rollout gate the master prompt and docs_governance require before any capital-at-risk
live trading is permitted. Investigating the repository first (the same discipline every prior
stage in this session has followed) found most of the raw evidence this stage needs to evaluate
already exists from earlier stages: `Validation.WalkForwardResult`/`PromotionGate` (stage 29),
`PaperTrading.ShadowDecisionEngine`/`ShadowDecisionRecord` (stage 30), and
`Reporting.PerformanceReport`/`PerformanceReportBuilder` (stage 34). What genuinely did not exist
anywhere: a way to combine those four pieces of evidence into one pass/fail readiness verdict, a
concept of "this specific machine, and only for a bounded time, is authorized to place live
orders," and a mechanism that automatically strips that authorization the instant a safety trip
occurs.

## Decision

### `SoakEvaluator`/`ShadowGateEvaluator` reuse existing report types; only the evaluators are new

Following stage 34's own "reused-shape convention" precedent (`PerformanceReportBuilder` computing
exactly what a later consumer needs), `Domain.LiveGating.SoakEvaluator` takes a
`Reporting.PerformanceReport` directly rather than raw trade/equity-curve lists — the trade-count
and drawdown statistics a soak gate needs are already computed there, so building a second
statistics pass would duplicate logic stage 34 already got right.
`Domain.LiveGating.ShadowGateEvaluator` similarly consumes `PaperTrading.ShadowDecisionRecord`
lists directly. Both evaluators, plus the pre-existing `Validation.PromotionGate`, combine into
`RolloutReadinessReport` via the new `Application.LiveGating.RolloutReadinessService` — a `static`
orchestrator (the same CA1822 "no instance state" pattern `SupplyChain.SoftwareBillOfMaterialsWriter`,
stage 35, already established) that calls all four evaluators and never re-implements any of their
threshold comparisons itself.

### `RolloutReadinessReport.IsReady` requires all four gates — deliberately not optional

Every prior "criteria" type in this codebase (`PromotionCriteria`, `SoakCriteria`,
`ShadowGateCriteria` themselves) is permissive-unless-configured: an unset threshold does not fail
the gate. `RolloutReadinessReport.IsReady`, by contrast, hard-requires all four sub-gate results
(`WalkForwardGate`, `PaperTradingGate`, `TestnetSoakGate`, `ShadowGate`) to independently pass, with
no way to configure one away. The individual evaluators stay flexible (an operator can tune
_thresholds_); whether the rollout gate itself is checked at all is not configurable, per the
master prompt's "backtesting, paper trading, Testnet, shadow mode and gated live rollout are
mandatory" rule.

### Machine-identity binding: a genuinely new mechanism, built on what Windows already provides

`Infrastructure.Security.MachineIdentityProvider` reads the Windows-generated,
per-installation, immutable `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid` registry value
(falling back to `Environment.MachineName` if unreadable), then SHA-256-hashes it before returning
— the opaque id an unlock is bound to never leaks the raw GUID or hostname to logs, IPC payloads,
or the audit trail. `Domain.Security.MachineBoundUnlock` combines this machine binding with a
time limit (`Instant`-based expiry, the same pattern `OwnerReauthenticationChallenge`, stage 33,
already established for time-boxed grants) — both conditions must hold for the grant to be usable,
so neither a stolen configuration copied to a different machine nor an unlock an operator forgot to
revoke can silently authorize trading. Revocation is permanent and one-way
(`MachineBoundUnlock.Revoke` throws if already revoked), the same "no un-revoke" convention
`Security.TrustedSigner.Revoke` (stage 35) already established.
`Security.MachineBoundUnlockRegistry` enforces "at most one active grant" — re-issuing requires the
prior grant to have expired or been explicitly revoked first — with the same lock-guarded
current-plus-append-only-history shape `TrustedSignerRegistry` uses.

### Authorization happens exactly once, in the hosted service — not inside `LiveTradingUnlockService`

An initial draft gave `Application.Security.LiveTradingUnlockService` its own
`AuthorizationService` dependency, checking `Permission.ActivateLiveMode` internally before issuing
a grant. Re-reading `TradeControl.TradeControlService`'s existing constructor (stage 33) — which has
zero `AuthorizationService` dependency — surfaced that this codebase's established convention keeps
all authorization checks exclusively in the IPC hosted-service layer, never inside the
Application-layer orchestrator itself. `LiveTradingUnlockService` was corrected to drop the
dependency entirely; `Service.IpcLiveGatingHostedService.HandleRequestAsync` now performs the
`Permission.ActivateLiveMode` check itself, only for the `"RequestUnlock"` operation, before ever
calling into the service.

### Manual micro-size phase: zero new mechanism, pure reuse of `PolicyOverride`

The master prompt's "manual micro-size phase" requirement needed no new sizing concept.
`LiveTradingUnlockService.RequestUnlock` immediately applies a `PolicyOverride` (already flowing
through `PolicyEngine`→`PositionSizingEngine` since stage 23/31) clamping `RiskPerTradePercent` to
0.1% and `MaxOrderNotional` to $10 the instant a grant is issued — an operator never gets full-size
live trading merely by unlocking. Escalating past micro-size is `GraduateFromMicroSize`, a
deliberately separate, explicit operator action that only succeeds while the calling machine
currently holds a valid unlock.

### Automatic revocation: a periodic poll, matching the `ClockJumpMonitor`/`AuditIntegrityMonitor` shape

`Domain.CircuitBreakers.CircuitBreakerEngine` and `Domain.Safety.SafetyStateMachine` are pure
Domain types with no event/callback mechanism of their own, so
`Application.Security.LiveTradingAutoRevocationMonitor` is a periodic-poll checker (the same shape
`Diagnostics.ClockJumpMonitor`/`Audit.AuditIntegrityMonitor`, stages 35/36, already use) rather
than an event subscription. `Service.LiveTradingAutoRevocationMonitorHostedService` runs on a
5-second interval — deliberately much shorter than `AuditIntegrityMonitorHostedService`'s 30-minute
cadence, given the significantly higher urgency of an unrevoked live-trading grant surviving past a
safety trip. Whenever the current machine holds a valid unlock and `SafetyStateMachine.State` is
`Halted` or `EmergencyStopped`, the monitor immediately calls `LiveTradingUnlockService.RevokeAsync`,
which disables `PolicyOverride.LiveTradingEnabled` and raises a `Critical` alert through
`NotificationDispatcher` — the same "detect, then raise a Critical alert" pattern this session has
now applied a fourth time.

### The dashboard's readiness panel always reports unavailable — honestly

`IpcLiveGatingHostedService`'s `GetRolloutReadiness` operation returns
`ReadinessReportAvailable = false` with a specific reason string, exactly matching stage 34/35's own
precedent for the same underlying gap: no live orchestration loop or persisted trade history exists
in this codebase yet to feed `RolloutReadinessService.Evaluate` real walk-forward/paper-trading/
Testnet-soak/shadow evidence. Populating the fields with fabricated or zeroed data would misrepresent
readiness; an honest "not available, here's why" is the correct minimal contract until that
orchestration exists.

## Consequences

- New `Domain.LiveGating`: `SoakCriteria`, `SoakResult`, `SoakEvaluator`, `ShadowGateCriteria`,
  `ShadowGateResult`, `ShadowGateEvaluator`, `RolloutReadinessReport`.
- New `Domain.Security`: `MachineBoundUnlock`, `MachineBoundUnlockRegistry`.
- New `Application.Security.IMachineIdentityProvider` port;
  `Infrastructure.Security.MachineIdentityProvider` implementation (uses
  `Microsoft.Win32.Registry`, already available on the `net10.0-windows` TFM with no new package
  reference).
- New `Application.Security.LiveTradingUnlockService`, `LiveTradingAutoRevocationMonitor`.
- New `Application.LiveGating.RolloutReadinessService` (static orchestrator).
- New `Contracts.Ipc`: `LiveGatingRequest`, `LiveGatingResponse`, `ILiveGatingIpcClient`,
  `LiveGatingIpcClient`, `LiveGatingIpcServer`; `IpcPipeNames.LiveGating` added.
- New `Service.IpcLiveGatingHostedService` (performs the `Permission.ActivateLiveMode`
  authorization check for `RequestUnlock`), `Service.LiveTradingAutoRevocationMonitorHostedService`
  (5-second poll); `Program.cs` registers `MachineIdentityProvider`, `MachineBoundUnlockRegistry`,
  `LiveTradingUnlockService`, `LiveTradingAutoRevocationMonitor`, and both hosted services.
- New `Desktop.ViewModels.LiveGatingViewModel` and a "Live Gating" tab in `MainWindow.xaml`
  (Request Unlock rendered in a deliberately alarming firebrick/bold style, matching the emergency
  controls established for `TradeControlViewModel` in stage 33).
- 92 new tests: 16 Domain (`SoakEvaluatorTests`, `ShadowGateEvaluatorTests`,
  `RolloutReadinessReportTests`, `MachineBoundUnlockTests`, `MachineBoundUnlockRegistryTests`), 17
  Application (`RolloutReadinessServiceTests`, `LiveTradingUnlockServiceTests`,
  `LiveTradingAutoRevocationMonitorTests`), 3 Infrastructure (`MachineIdentityProviderTests`), 4
  Contracts (`LiveGatingIpcClientServerTests`), 10 Desktop (`LiveGatingViewModelTests` +
  `FakeLiveGatingIpcClient`). Full solution: 1,899 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Giving `LiveTradingUnlockService` its own `AuthorizationService` dependency** — rejected after
  re-confirming `TradeControlService`'s existing zero-dependency precedent; authorization belongs
  exclusively in the IPC hosted-service layer in this codebase.
- **A new global "size multiplier" concept for the manual micro-size phase** — rejected: the
  existing `PolicyOverride`/`PolicyEngine.ApplyUserOverride` mechanism already flows through
  `PositionSizingEngine`; inventing a parallel sizing concept would duplicate infrastructure the
  objective does not call for.
- **Subscribing `LiveTradingAutoRevocationMonitor` to a `SafetyStateMachine` event/callback** —
  rejected: `SafetyStateMachine`/`CircuitBreakerEngine` are pure Domain types with no eventing
  mechanism, and adding one solely for this consumer would introduce infrastructure precedent this
  stage's objective does not require; the periodic-poll shape already used by
  `ClockJumpMonitor`/`AuditIntegrityMonitor` was reused instead.
- **Making every field of `RolloutReadinessReport` optional/configurable-away, matching
  `PromotionCriteria`'s own permissive convention** — rejected: the master prompt states gated live
  rollout is mandatory, not configurable away; `IsReady` hard-requires all four sub-gates.
- **Populating `GetRolloutReadiness`'s response with zeroed/placeholder evidence so the dashboard
  panel always "shows something"** — rejected: this codebase has no live orchestration loop
  producing real walk-forward/paper-trading/Testnet-soak/shadow evidence yet; an honest
  "unavailable, here's why" (the same convention stage 34/35 already established) is correct until
  that orchestration exists.
