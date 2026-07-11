# ADR 0005: Secrets, Identity, and Local Authorization

## Status

Accepted

## Context

Stage 04 requires a DPAPI/Credential Manager vault, Windows identity, Owner/Operator/Viewer
authorization, and owner re-authentication for dangerous actions — without exposing credentials
anywhere (logs, exports, diagnostics) and without letting a stored Binance key ever declare
withdrawal permission.

## Decision

### DPAPI vault, not Windows Credential Manager

The master prompt allows either "Windows Credential Manager and/or DPAPI". `DpapiSecretVault`
(Infrastructure) uses `System.Security.Cryptography.ProtectedData` with
`DataProtectionScope.CurrentUser` directly, storing one encrypted file per secret under
`%LOCALAPPDATA%\TradingBot\secrets`, rather than calling the Credential Manager COM API. DPAPI
handles arbitrary byte blobs (an API key, a passphrase hash, anything), whereas Credential
Manager is shaped around username/password pairs specifically; since `ISecretVault`'s contract
is "store arbitrary bytes under a key," DPAPI is the more direct fit. The `ISecretVault` port
carries no DPAPI-specific assumption, so a Credential-Manager-backed (or, later, an HSM-backed)
implementation could be added without touching any caller.

Storage medium is the local filesystem in this stage; stage 06 migrates the medium to the
audited SQLite database while keeping the DPAPI encryption boundary and the `ISecretVault`
contract identical.

### Vault keys are validated before touching the filesystem

`DpapiSecretVault.ResolvePath` rejects any key that isn't `[A-Za-z0-9_-]{1,100}` before building
a file path. An unvalidated key like `"../../evil"` must never be allowed to resolve outside the
vault's root directory — this is the same "hostile-input treatment" principle
docs_governance/05_Security_Standards.md applies to imported settings, applied here to vault
keys.

### Two authorization gates, one decision point

`RolePermissions` (Domain) is a fixed, code-defined `Role → Permission` matrix — the
authorization equivalent of `SafetyCeilings` from stage 03: no runtime path grants a role a
permission outside this table. A subset of permissions (`ActivateLiveMode`,
`ChangeRiskSettings`, `ManageApiCredentials`, `ManageUserRoles`) are marked
`RolePermissions.DangerousActions` and require, in addition to holding `Role.Owner`, a
currently-valid `OwnerReauthenticationChallenge` grant. `EmergencyStop` is deliberately *not*
dangerous in this sense — a safety action must never be made harder to invoke by an extra
authentication step.

`AuthorizationService.Authorize` is the single point that combines both checks and returns one
`AuthorizationDecision`, so no caller has to remember to separately check role and
re-authentication and combine the results itself.

### Owner re-authentication re-validates the real Windows password

`IOwnerCredentialVerifier`'s production implementation, `WindowsLogonOwnerCredentialVerifier`,
calls the Win32 `LogonUser` API (`LOGON32_LOGON_NETWORK`, which validates credentials without
creating an interactive session or touching the user profile) against the *current* Windows
account. This makes "owner re-authentication" genuinely a re-proof of Windows identity, not a
separately invented passphrase store the operator has to manage. `OwnerReauthenticationChallenge`
(Domain) is an explicit state machine (`Pending → Verified/Failed/Expired`), consistent with the
stage 02 pattern, with a hard-coded `MaxFailedAttempts = 5` lockout satisfying the "authentication
throttling" requirement from docs_governance/05_Security_Standards.md.

`LogonUser`'s password parameter is a marshaled `string`, which — unlike a
`SecureString`-based API (deprecated across modern .NET, with no non-deprecated replacement for
this specific Win32 call) — cannot be proactively zeroed and is left for the garbage collector.
This is an accepted, documented trade-off of using the classic Win32 logon API rather than an
unimplemented alternative.

### Two concurrency bugs were found and fixed while writing this stage's tests

Writing `OwnerReauthenticationServiceTests.ConcurrentVerifyAttempts_...` surfaced a real bug:
`OwnerReauthenticationChallenge.RecordFailedAttempt` incremented `FailedAttemptCount` and called
`TransitionTo(Failed, ...)` with no lock, so (a) a call arriving after the challenge had already
locked out would throw `InvalidStateTransitionException` instead of being a safe no-op, and (b)
concurrent calls could race on the counter. Both `RecordFailedAttempt` and
`RecordSuccessfulVerification` now hold their own private lock around the whole operation — the
same pattern `Order.RecordFill`/`Position.Increase` established in ADR 0003 stage 02. The
Application-layer test double `InMemorySecretVault.RetrieveAsync` (test-only code) also had a
subtler bug: `TryGetValue(...) ? value : null` let the compiler infer a common `byte[]?` type for
the ternary, so a missing key's `null` branch went through `byte[]`'s implicit conversion to
`ReadOnlyMemory<byte>` — which turns a null array into an *empty, non-null* `ReadOnlyMemory`
before it ever reached the `Nullable<ReadOnlyMemory<byte>>` wrapper — making a missing secret
indistinguishable from a stored empty one. Rewritten as two explicit `return` statements, each
directly target-typed to the nullable wrapper.

### No logging in this stage's Infrastructure code

`DpapiSecretVault`, `WindowsIdentityProvider`, and `WindowsLogonOwnerCredentialVerifier`
deliberately emit no log output at all. Structured logging and its redaction guarantees arrive
in stage 07; adding ad hoc logging calls here first would risk an accidental plaintext or even
ciphertext leak into a log sink before the redaction infrastructure that's supposed to prevent
exactly that exists.

### Withdrawal permission is rejected at declaration time, not just verified later

`SecretDescriptor.Create` throws `WithdrawalPermissionProhibitedException` unconditionally if the
caller declares `DeclaredApiPermission.Withdraw`. This is a declared assertion at storage time,
not a verified fact — actually querying Binance for a key's real permission set requires account
endpoints that don't exist until stage 10. Rejecting the declaration now gives the "Binance
withdrawal permission is prohibited" non-negotiable rule an enforcement point from the very first
stage capable of storing a credential at all, on top of whatever stage 10 later verifies against
the exchange itself.

## Consequences

- An unrecognized Windows account resolves to no `Role` at all (`UserDirectory.Resolve` returns
  `null`), never a default like Viewer — fail-closed for unrecognized identities, requiring an
  Owner to explicitly onboard every subject.
- `CredentialVaultService` and `AuthorizationService` are separate concerns: the vault service
  never checks permissions itself, and the authorization service never touches the vault. A
  caller (a future command handler, stage 05+) is responsible for calling
  `AuthorizationService.Authorize` before invoking a vault operation; this keeps each service
  single-purpose and independently testable.
- `PolicyEngine` (stage 03) and `OwnerReauthenticationService`/`UserDirectory`/
  `CredentialVaultService` (this stage) all follow the same shape: an in-memory, lock-protected,
  append-only history pending stage 06 persistence. This is now an established pattern across
  three stages, not a one-off.

## Alternatives Considered

- **A separately invented "confirmation password" stored via DPAPI, checked instead of the real
  Windows password** — rejected: it would require yet another secret for the operator to manage
  and remember, when the whole point of "owner re-authentication" is proving the operator is
  still who Windows already says they are.
- **`CredUIPromptForWindowsCredentials` (the native Windows credential prompt dialog)** —
  rejected for this stage: it is a UI-level native dialog most naturally invoked from the WPF
  Desktop project, which doesn't yet exist functionally (stage 31+). `IOwnerCredentialVerifier`
  is a clean seam a later stage could swap to use that dialog's result instead of a raw password
  string, without changing `OwnerReauthenticationService`.
