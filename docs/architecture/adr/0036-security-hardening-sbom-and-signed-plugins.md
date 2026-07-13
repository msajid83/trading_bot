# ADR 0036: Security Hardening, SBOM, and Signed Plugins

## Status

Accepted

## Context

Stage 35's objective — "scanning, SBOM, secret detection, secure imports, plugin signing,
anti-tamper policy, signed updates and adversarial tests" — names seven distinct security
mechanisms, none of which existed as a complete, wired-up capability before this stage, but two of
which had already been explicitly earmarked for it by name in earlier ADRs:

- ADR 0002 (stage 01): "Escalating to `signatureValidationMode=require` with pinned
  repository-signer fingerprints is deferred to stage 35 (Security Hardening / SBOM / Signed
  Plugins), where SBOM tooling and a certificate-rotation process are the actual objective."
- ADR 0018 (stage 17): "Managing a trusted-signer list is stage 35's stated objective... What this
  stage does *not* build is a registry of *which* public keys are trusted, a certificate chain, or
  a rotation process."

Both point at the same missing piece: a trusted-signer certificate list with add/revoke rotation.
Beyond that, this stage inspected the rest of the codebase for pre-existing-but-unwired mechanisms
before building anything new, and found one: `IAuditLogRepository.VerifyChainIntegrityAsync` (built
alongside the durable audit log in stage 07) had zero callers anywhere in the Service host — the
same "wire up an already-built service" pattern stages 31/33/34 each already applied to a different
dormant mechanism.

## Decision

### `TrustedSignerRegistry` is the trusted-signer list both ADR 0002 and ADR 0018 deferred here,
### shared by both plugin signing and update signing

`Domain.Security.TrustedSignerRegistry` starts empty and stays fail-closed by construction — the
same "deny by default" posture `Application.Security.UserDirectory` established for role
resolution (stage 09). `AddSigner`/`RevokeSigner` are two explicit, separately audited operations;
rotating a compromised key is "add the new signer, then revoke the old one," never an in-place key
replacement, so `History` always shows exactly which key was trusted at any point in time.
`VerifySignature` succeeds if *any* currently active signer verifies — a revoked signer's key is
never consulted again, even if it would otherwise verify. The same registry type backs both
`Strategies.StrategyManifestVerifier.VerifyAgainstTrustedSigners` (plugin signing) and
`Updates.UpdatePackageVerifier.Verify` (signed updates), since "which public keys does this
platform trust" is one policy question, not two.

### `StrategyInstance` gains a second `Validate` overload; the original single-key overload is
### untouched

Preserving compatibility (a standing master-prompt requirement) meant the existing
`Validate(ECDsa, ...)` — used by every stage-17/18+ caller and test — could not change signature or
behavior. A new `Validate(TrustedSignerRegistry, ...)` overload was added instead, and the
duplicated compatibility/parameter-validation logic between the two was factored into a private
`CompleteValidation` helper so the two entry points differ only in how the signature itself is
checked, not in what happens after.

### `UpdatePackageManifest`/`Signer`/`Verifier` mirror `StrategyManifest`'s mechanism exactly, for a
### genuinely different artifact

The objective's "signed updates" is a distinct concept from "signed plugins" (an application
update package, not a strategy plugin), but the underlying problem — sign a canonical byte
encoding with ECDSA/SHA-256, verify against a trusted-signer list — is identical, so
`Domain.Updates` reuses `StrategyManifest.GetSignableContent`'s exact length-prefixed-field
technique rather than inventing a second signing scheme. `UpdatePackageVerifier.Verify` also checks
that the manifest's declared `PackageSha256` matches the hash of the bytes actually downloaded — a
validly-signed manifest naming the wrong hash is exactly as dangerous as no signature, since it
would let a correctly-signed manifest vouch for substituted package bytes.

### `SecretPatternScanner` is value-shape detection, deliberately distinct from the two existing
### name-based checks

`Application.Configuration.SecretFreeGuard` and `Infrastructure.Diagnostics.Logging.SensitiveDataRedactor`
(both pre-existing) check *property names* on structured DTOs. Neither can say anything about a
blob of free text with no property names at all — an imported configuration document, say.
`Domain.Security.SecretPatternScanner` fills that gap with four narrow, low-false-positive regexes
(PEM private key headers, AWS-shaped access key ids, Bearer tokens, and
`key`/`secret`/`token`/`password`-labelled assignments) and deliberately *never* flags a bare
long hex/base64 string on its own — `SensitiveDataRedactor`'s own doc comment already named exactly
this failure mode (it would flag the platform's own audit-chain hashes as false positives), and
this scanner avoids repeating it.

### `ConfigurationImporter` gains two new rejection gates, run before any JSON parsing at all

"Secure imports" and "hostile-input treatment for imported settings"
(docs_governance/05_Security_Standards.md) are satisfied by two new checks in
`ConfigurationImporter.ImportUserOverride`, both ahead of the existing JSON-deserialization step:
a 64 KB document-size cap (an operator override never legitimately needs more; a larger payload is
either malformed or a parser-targeted denial-of-service attempt) and a `SecretPatternScanner.Scan`
pass over the raw text (an operator override must never carry anything secret-shaped, regardless of
whether it would otherwise parse into valid fields).

### `AuditIntegrityMonitor` is the anti-tamper policy — wiring a stage-07 mechanism to the stage-34
### alerts pipeline

`IAuditLogRepository.VerifyChainIntegrityAsync` already existed, fully built and tested, with no
caller anywhere in the Service host. `Application.Audit.AuditIntegrityMonitor.CheckAsync` calls it
and, on any detected break, raises an `AlertSeverity.Critical`/`AlertCategory.System` alert through
the `NotificationDispatcher` stage 34 built — the same "wire up an already-built service" pattern
this session has now applied four times (`PolicyEngine` in stage 31, the re-authentication system in
stage 33, `EmergencyStop`→alert in stage 34, and this). `Service.AuditIntegrityMonitorHostedService`
runs the check on a 30-minute timer for the lifetime of the Service, the same `Task.Delay`-loop
shape `Worker`'s own heartbeat already uses.

### SBOM and dependency-vulnerability scanning: a self-authored minimal format plus the .NET SDK's
### own advisory-feed check, never a new NuGet dependency

`Domain.SupplyChain.SoftwareBillOfMaterials` is deliberately not a full CycloneDX/SPDX
implementation — this codebase has no need for either spec's full surface, and hand-rolling a
minimal, CycloneDX-shaped JSON document avoids a third-party SBOM-generation package for output
this simple, consistent with this session's established BCL-over-third-party-package preference
(ADR 0032, ADR 0035). `Infrastructure.SupplyChain.PackagePropsReader` reads
`Directory.Packages.props` — ADR 0002's own "pinned dependencies" source of truth — directly via
XML parsing, so the SBOM's component list is guaranteed to match exactly what CPM actually pins,
with no separate list to fall out of sync. `Infrastructure.SupplyChain.DotnetVulnerabilityScanner`
wraps `dotnet list package --vulnerable --include-transitive --format json` (the .NET SDK's own
NuGet-advisory-feed-backed check) via an injectable `IProcessRunner`, so the JSON-parsing logic is
fully unit-testable against canned CLI output without a live network call or a real `dotnet`
invocation in the test suite. `DependencyScanReport.HasBlockingFindings` names High/Critical
findings as the build-gate signal, mirroring how `TreatWarningsAsErrors` already fails the build on
a static-analysis violation.

### `build/generate-sbom.ps1` / `build/scan-vulnerabilities.ps1` are thin, untested wrappers — the
### real logic lives in tested C#

Consistent with `build.ps1`/`test.ps1`/`clean.ps1`'s own precedent (none of which are themselves
unit tested), the two new scripts are simple wrappers: `generate-sbom.ps1` parses
`Directory.Packages.props` directly for a self-contained, no-build-required SBOM snapshot;
`scan-vulnerabilities.ps1` shells to `dotnet list package --vulnerable` and fails on any reported
finding. The parsing/building logic they exercise conceptually is the same logic already fully
unit-tested in `Domain.SupplyChain`/`Infrastructure.SupplyChain`.

### `NuGet.config`'s `signatureValidationMode` stays `accept`, not escalated to `require`, this
### stage — a deliberate, safety-first deferral

ADR 0002 named this escalation as part of stage 35's job, but doing it correctly requires a
maintained list of trusted repository-signer certificate fingerprints verified against nuget.org's
actual current signing infrastructure — something that cannot be safely hardcoded without live
verification, and ADR 0002's own "Alternatives Considered" section already rejected doing this
blind ("without a maintained trusted-signer list this only produces `NU3034` restore failures for
every package"). Flipping this without that verification risks breaking `dotnet restore` for the
entire team, a compatibility/build-availability cost far larger than the marginal security benefit
in an environment that cannot verify the fingerprints being pinned. This is recorded as a known
limitation, not silently dropped — see Consequences.

## Consequences

- New `Domain.Security` additions: `TrustedSigner`, `TrustedSignerEventType`,
  `TrustedSignerRegistryEvent`, `TrustedSignerRegistry`, `SecretPatternKind`, `SecretFinding`,
  `SecretPatternScanner`.
- New `Domain.Updates` namespace (3 files): `UpdatePackageManifest`, `UpdatePackageSigner`,
  `UpdatePackageVerifier`.
- New `Domain.SupplyChain` namespace (5 files): `PackageComponent`, `SoftwareBillOfMaterials`,
  `VulnerabilitySeverity`, `VulnerabilityFinding`, `DependencyScanReport`.
- `Domain.Strategies.StrategyManifestVerifier` gains `VerifyAgainstTrustedSigners`;
  `StrategyInstance` gains a `Validate(TrustedSignerRegistry, ...)` overload alongside the
  unchanged `Validate(ECDsa, ...)`, both now sharing a `CompleteValidation` private helper.
- New `Infrastructure.SupplyChain` namespace (5 files): `PackagePropsReader`,
  `SoftwareBillOfMaterialsWriter`, `IProcessRunner`, `SystemProcessRunner`,
  `DotnetVulnerabilityScanner`.
- `Application.Configuration.ConfigurationImporter` gains a 64 KB document-size cap and a
  `SecretPatternScanner` check, both ahead of JSON deserialization.
- New `Application.Audit.AuditIntegrityMonitor`; new `Service.AuditIntegrityMonitorHostedService`
  (30-minute periodic check); `Program.cs` registers `TrustedSignerRegistry` (empty by default) and
  both new Audit services.
- New `build/generate-sbom.ps1` and `build/scan-vulnerabilities.ps1` scripts.
- `NuGet.config`'s `signatureValidationMode` remains `accept` — escalating to `require` needs a
  network-verified, maintained trusted-signer fingerprint list that is an operational task outside
  what this stage can safely automate without live verification capability. Flagged as a known
  limitation for a future stage or an operator's own `dotnet nuget trust source` setup.
- 113 new tests across Domain/Application/Infrastructure covering normal, boundary, failure,
  concurrency, recovery, and adversarial scenarios (tampered signatures, revoked signers, stolen
  signatures transplanted onto different content, oversized/secret-laden imports, malformed
  vulnerability-scan JSON). Full solution: 1771 tests passing, 0 warnings, 0 errors;
  `TradingBot.ArchitectureTests` unchanged at 9 tests.

## Alternatives Considered

- **A full CycloneDX or SPDX SBOM library dependency** — rejected: this codebase has no downstream
  consumer requiring strict spec compliance; a minimal, CycloneDX-shaped self-authored JSON
  document is sufficient and avoids a new third-party package for output this simple.
- **A separate `TrustedSignerRegistry` per purpose (one for plugins, one for updates)** — rejected:
  "which public keys does this platform trust" is one policy question; nothing about the
  verification mechanism differs between a strategy manifest and an update package manifest, so one
  registry type (instantiated once or more by the caller, if isolation is ever wanted) is simpler
  than two near-identical types.
  Widening `StrategyInstance.Validate`'s existing single-key overload instead of adding a second
  overload — rejected: would break every existing stage-17/18+ caller and test; "preserve
  compatibility" is a standing requirement, and a second overload sharing a private helper achieves
  the same code reuse without touching the tested original.
- **A bare-hex/base64 heuristic in `SecretPatternScanner`** — rejected: would flag this platform's
  own audit-chain hashes (and any other legitimately hex-shaped data) as false positives, the exact
  failure mode `SensitiveDataRedactor`'s own doc comment already identified and avoided.
- **Escalating `NuGet.config`'s `signatureValidationMode` to `require` with a hardcoded fingerprint
  list** — rejected: cannot be safely verified in this environment, and ADR 0002 itself already
  named the exact failure mode (restore breaks for everyone) this would risk.
- **A new console-app project for SBOM/vulnerability-scan tooling** — rejected: would need new
  `ArchitectureTests` layering rules and solution-file wiring for marginal benefit; the real logic
  lives in already-referenced Domain/Infrastructure classes, and thin PowerShell wrappers
  (consistent with `build.ps1`/`test.ps1`/`clean.ps1`) are sufficient to invoke them operationally.
