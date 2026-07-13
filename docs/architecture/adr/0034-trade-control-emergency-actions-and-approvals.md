# ADR 0034: Trade Control, Emergency Actions, and Approvals

## Status

Accepted

## Context

Stage 33's objective — "advisory/manual/automatic modes, approvals, pause/resume, cancellations,
controlled close, latched emergency stop and re-authentication" — reads as eight new capabilities,
but inspecting the repository first showed that most of the underlying Domain primitives already
existed, unused: `Configuration.OperatingMode.LiveShadow/LiveManual/LiveAutonomous` (stage 03) are
exactly "advisory/manual/automatic"; `Bot.BotStateMachine.Pause`/`Resume`/`EmergencyStop` and
`Safety.SafetyStateMachine.EmergencyStop` (both stage 02) already implement pause/resume and a
latched emergency stop (`BotOperationalState.EmergencyStopped`'s own transition table permits it
from every other state and forbids leaving except via `ShuttingDown` — a full restart, not an
in-place resume); `Execution.OrderExecutionCoordinator.CancelAsync` (stage 25) already implements
cancellation; and a complete owner re-authentication system —
`Security.{UserIdentity, Role, Permission, RolePermissions, AuthorizationService,
OwnerReauthenticationService, IOwnerCredentialVerifier}` plus a real Windows-backed
implementation (`Infrastructure.Security.WindowsLogonOwnerCredentialVerifier`,
`WindowsIdentityProvider`) — already existed from an earlier security-standards stage with zero
consumers anywhere in the Service host. `Permission.EmergencyStop` already existed too, with its
own doc comment stating the exact design principle this stage had to preserve: "Deliberately not
'dangerous' in the re-authentication sense — a safety action must never be made harder to invoke."

What did not exist: the orchestration connecting these pieces together, an operator-approval
workflow for `LiveManual` mode, an operator-initiated controlled close, and any IPC/UI surface for
any of it.

## Decision

### `TradeControlService` orchestrates; it never duplicates the logic it orchestrates

Every capability in `Application.TradeControl.TradeControlService` — pause/resume, cancellation,
controlled close, emergency stop, and approval routing — delegates to a pre-existing method on
`BotStateMachine`, `SafetyStateMachine`, or `OrderExecutionCoordinator`. This class adds only two
genuinely new things: `TradeApprovalQueue` (holding a risk-approved intent between "risk approved
it" and "an operator approved it") and the routing decision of which path a
`OperatingMode.LiveManual` vs. `LiveAutonomous` intent takes.

### `OperatingMode` decides routing; `TradeIntentState.Approved` never gets a new state

Rather than adding a new `TradeIntentState` (e.g. "PendingOperatorApproval") to the already-tested
`TradeIntents.TradeIntent` state machine, an intent stays `Approved` (risk-approved) for its whole
time in `TradeApprovalQueue` — the "pending operator sign-off" concept lives entirely in the
queue's own state, not the intent's. This keeps `TradeIntent`'s well-tested transition table
untouched and matches this session's established pattern of preferring additive, non-invasive
extensions over widening an already-tested state machine.

### Controlled close bypasses `Risk.PreTradeRiskEngine` — the same reasoning `BacktestEngine` and
### `PaperTradingEngine` already established, extended to a genuinely new justification

Most of `PreTradeRiskEngine`'s twelve checks are entry-oriented (correlation exposure, notional
limits, spread) and would make no sense — or would actively block — an operator's own request to
reduce an existing position's risk. Unlike stage 28/30's justification ("no real capital at
risk"), a controlled close *does* touch real capital, but the bypass is still safe: a controlled
close can only ever shrink an existing position (full-quantity opposite-side market order), never
open a new one or increase size, so skipping entry-risk checks here cannot increase exposure.

### `Permission.ManageTradeExecution` (new, not dangerous) vs. `Permission.ApproveTradeIntent`
### (new, dangerous) — extending the existing safety-action-vs-capital-commitment split

`Permission.EmergencyStop`'s own doc comment established the principle this stage had to extend
consistently: actions that only pause, remove, or reduce existing exposure must never be gated
behind re-authentication, since that would make risk-*reducing* actions harder to invoke.
`ManageTradeExecution` (pause/resume/cancel/controlled-close) follows that same reasoning and is
added to `RolePermissions.DangerousActions`' opposite set — Operator-level, no re-auth.
`ApproveTradeIntent` is the inverse: approving a `LiveManual` trade commits *new* real capital, the
same tier of consequence as the already-dangerous `ActivateLiveMode`, so it is added to
`DangerousActions` and requires a fresh `OwnerReauthenticationService` grant.

### One trade-control pipe, one `Operation`-discriminated request — the same shape `PolicyRequest`
### already established

`Contracts.Ipc.TradeControlRequest`/`TradeControlResponse` cover eight operations (Pause, Resume,
EmergencyStop, GetPendingApprovals, ApproveTradeIntent, RejectTradeIntent,
RequestReauthChallenge, VerifyReauthChallenge) through one request/response shape, mirroring
stage 32's `PolicyRequest`. Every operation carries the acting subject's Windows SID and display
name; `IpcTradeControlHostedService` resolves their `Role` via `UserDirectory.Resolve` (an
unrecognized subject is denied — fail closed, per `UserDirectory`'s own stage-09 doc comment) and
authorizes every action through `AuthorizationService.Authorize` before dispatching.

### No open orders/positions are tracked anywhere yet — `EmergencyStop` is real but has nothing to
### act on in this build

Consistent with ADR 0032/0033's finding that no live orchestration loop or persisted order/
position store exists in this codebase yet, `IpcTradeControlHostedService`'s `EmergencyStop`
handler calls `TriggerEmergencyStopAsync` with empty order/position lists. The mechanism —
latching both state machines, then attempting to cancel every supplied order and close every
supplied position, one failure never stopping the rest — is real, complete, and fully tested
against `TradeControlService` directly; it simply has nothing to act on until a future stage adds
a live loop that tracks what is actually open.

## Consequences

- `Domain.Security.Permission` gains two members (`ApproveTradeIntent` — dangerous,
  `ManageTradeExecution` — not dangerous); `RolePermissions`' matrix and `DangerousActions` set
  updated accordingly.
- New `TradingBot.Application.TradeControl` namespace (5 files): `PendingApproval`,
  `TradeApprovalQueue`, `TradeControlOutcome`, `EmergencyStopResult`, `TradeControlService`.
- New Contracts.Ipc types (6 files): `PendingApprovalDto`, `TradeControlRequest`,
  `TradeControlResponse`, `ITradeControlIpcClient`/`TradeControlIpcClient`/`TradeControlIpcServer`;
  one new pipe (`IpcPipeNames.TradeControl`).
- `TradingBot.Service`: new `IpcTradeControlHostedService`; `Program.cs` registers
  `SafetyStateMachine` (previously constructed but never registered),
  `UserDirectory`/`IWindowsIdentityProvider`/`IOwnerCredentialVerifier`/
  `OwnerReauthenticationService`/`AuthorizationService` (all built in an earlier stage, zero
  consumers until now — the same "wire up an already-built service" pattern stage 31 applied to
  `PolicyEngine`), `TradeApprovalQueue`, `TradeControlService`.
- `TradingBot.Desktop`: new `TradeControlViewModel` and a fourth `MainWindow` tab (Pause/Resume,
  a latched Emergency Stop control, the owner re-authentication challenge/verify flow via a
  `PasswordBox`, and the pending-approvals grid with Approve/Reject).
- No changes to `TradeIntent`'s state machine, `BotStateMachine`, `SafetyStateMachine`,
  `OrderExecutionCoordinator`, or any existing Security type's behavior — every one of them is
  reused exactly as already built and tested.
- 48 new tests across four projects (`RolePermissionsTests` extended — Domain, +6;
  `TradeApprovalQueueTests`/`TradeControlServiceTests` — Application, 22;
  `TradeControlIpcClientServerTests` — Contracts, 4; `TradeControlViewModelTests` — Desktop, 17),
  covering normal, boundary, failure, concurrency, and recovery scenarios. Full solution: 1600
  tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.
- `TradingBot.Desktop.csproj` gains an `InternalsVisibleTo` entry for `TradingBot.Desktop.Tests`
  (mirroring `TradingBot.Infrastructure.csproj`'s existing one), letting
  `TradeControlViewModelTests` substitute a fake identity instead of resolving the real
  `WindowsIdentity.GetCurrent()`.

## Alternatives Considered

- **Adding a new `TradeIntentState` for "pending operator approval"** — rejected: would widen an
  already-tested Domain state machine for a concept (queue membership) that is entirely a
  Application-layer, in-memory tracking concern; `TradeApprovalQueue` holding the intent is
  sufficient and keeps `TradeIntent` untouched.
- **Running `Risk.PreTradeRiskEngine` against a controlled close** — rejected: most checks are
  entry-oriented and would either reject a legitimate risk-reducing action outright or require
  fabricating exchange/account context specifically to satisfy them, the same reasoning ADR 0029
  already used to justify bypassing pre-trade risk for backtesting.
- **Gating pause/resume/cancel/controlled-close behind re-authentication "to be safe"** — rejected:
  this would directly contradict `Permission.EmergencyStop`'s own established principle that a
  safety/risk-reducing action must never be made harder to invoke; consistency with that principle
  was judged more important than a blanket "everything dangerous" policy.
- **Three or more separate trade-control pipes (one per action)** — rejected: all eight operations
  share the same acting-subject/authorization/success-or-error shape and are never issued
  concurrently by a single operator action; one discriminated pipe is less transport boilerplate.
- **Auto-provisioning a first Owner so the trade-control flow is immediately usable** — rejected:
  `UserDirectory`'s own stage-09 design is deliberately fail-closed (an unrecognized subject
  resolves to no role, never a default); auto-provisioning would silently grant trust to whoever
  happens to run the Service first, which is exactly the failure mode fail-closed design exists to
  prevent. Onboarding the first Owner is left to a future stage's setup flow.
