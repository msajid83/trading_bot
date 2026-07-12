# ADR 0018: Strategy Plugin Framework

## Status

Accepted

## Context

Stages 12-16 built the indicator, price-action, microstructure, signal-scoring, and regime-
classification libraries a trading strategy needs to read. None of them define what a *strategy*
actually is, how one is safely admitted to run, or — most critically — how the platform prevents a
strategy from doing what the master prompt absolutely forbids: "Strategies generate TradeIntent
objects only; they never call Binance or place orders." Stage 17's objective — signed plugin
contracts, lifecycle, parameter validation, compatibility declarations, and direct-exchange-access
prevention — is that missing boundary.

ADR 0002 already earmarked the heavier half of "signed plugins" for later: "Escalating to
`signatureValidationMode=require` with pinned repository-signer fingerprints is deferred to stage
35 (Security Hardening / SBOM / Signed Plugins), where SBOM tooling and a certificate-rotation
process are the actual objective." That is, a trusted-signer certificate list and rotation process
is explicitly stage 35's job, not stage 17's. This stage's scope is therefore the *mechanism* —
real cryptographic manifest signing and verification, a runnable lifecycle, parameter/compatibility
validation, and the strongest available exchange-access prevention — not the operational
certificate-management infrastructure around it.

## Decision

### The entire contract lives in `Domain.Strategies`, exploiting Domain's zero project references

`TradingBot.Domain.csproj` has no `<ProjectReference>` at all — not to Application, not to
Infrastructure, nothing. Putting `IStrategy`, `StrategyContext`, and every supporting type there
means a strategy plugin compiled only against this contract has *no code path to the network*, not
merely a convention asking it not to reach for one: there is nothing in its own dependency graph
that could hold an `HttpClient`, a WebSocket, or a Binance client. This is the strongest structural
guarantee available without building a full assembly-sandboxing plugin host (which stage 35's
"Security Hardening" scope, not this stage's, is positioned to add if ever needed). Two new
`ArchitectureTests` (`StrategyPluginSandboxTests`) pin this down explicitly — checking
`TradingBot.Domain.Strategies` specifically for both outward-layer and networking-namespace
dependencies — rather than relying solely on the coarser, pre-existing whole-assembly
`Domain_ShouldNotDependOnAnyOtherLayer` check, so a future reader sees the exchange-access
guarantee named and tested in its own right.

### Signing uses real ECDSA/SHA-256, not a placeholder, but no trusted-signer list yet

`StrategyManifest.GetSignableContent()` produces a canonical, length-prefixed byte encoding of
every manifest field (the same collision-proof technique `Audit.AuditChainHasher` established in
stage 06), which `StrategyManifestSigner`/`StrategyManifestVerifier` sign and verify with
`ECDsa`/SHA-256 — the same class of real, working cryptographic primitive
`Infrastructure.Binance.BinanceRequestSigner`'s HMAC-SHA256 already demonstrated for Binance
request signing. `StrategyInstance.Validate` will not move an instance past
`StrategyLifecycleState.Registered` unless verification succeeds against the public key the caller
supplies. What this stage does *not* build is a registry of *which* public keys are trusted, a
certificate chain, or a rotation process — an operator (or, later, an automated pipeline) supplies
the verification key directly today; managing a trusted-signer list is stage 35's stated objective,
and building it prematurely here would duplicate work ADR 0002 already scoped elsewhere.

### Lifecycle reuses `StateMachineEntity<TState>` exactly as every prior lifecycle entity does

`StrategyInstance` follows the identical pattern as `TradeIntent`, `Signal`, and `BotStateMachine`:
a declared transition table, `TransitionTo` doing the enforcement, and an append-only history. One
consequence worth calling out: because the transition table only defines `Registered`'s two
outgoing edges (`Validated`, `Rejected`), calling `Validate` a second time — after the instance has
already resolved to either terminal outcome — fails closed with `InvalidStateTransitionException`
automatically, with no extra guard code needed in `Validate` itself. `Validate` performs three
checks in order (signature, compatibility, parameters) and transitions to `Rejected` with a
specific recorded reason at the first failure, rather than collecting all three failure reasons —
unlike `StrategyParameterValidator` (which does collect every parameter violation at once, matching
`Configuration.TradingPolicy.Validate`'s stage-03 precedent), these three checks are independent
gates where the first failure already answers "why was this strategy rejected" without needing the
other two evaluated.

### Parameter validation collects every violation; parameter reading falls back to declared defaults

`StrategyParameterValidator.Validate` checks every declared parameter against whatever values were
supplied — missing required parameters, wrong types, out-of-range numeric values, and unrecognized
parameter names — accumulating every violation rather than stopping at the first, the same approach
stage 03's `TradingPolicy.Validate` established. `StrategyParameterReader` is the read-side
counterpart: given the same schema and provided values, it returns a typed value, falling back to
the schema's declared default when nothing was supplied — deliberately tied to the same schema a
caller should have already run through the validator, so a strategy implementation reads its own
parameters without re-implementing type parsing or default-resolution itself.

### Compatibility reuses the BCL `Version` type, matching the existing `processVersion` convention

`StrategyCompatibility` expresses a minimum/maximum platform version using `System.Version` rather
than inventing a bespoke SemVer value object — `Service/Program.cs` already resolves
`typeof(Worker).Assembly.GetName().Version` for its own `processVersion` field, so reusing the same
BCL type keeps a future caller's compatibility check a direct, unit-free comparison against that
existing value.

## Consequences

- New `TradingBot.Domain.Strategies` namespace (13 files): `StrategyParameterType`;
  `StrategyParameterDefinition`; `StrategyParameterValidationResult`; `StrategyParameterValidator`;
  `StrategyParameterReader`; `StrategyCompatibility`; `StrategyManifest`; `StrategyManifestSigner`;
  `StrategyManifestVerifier`; `StrategyLifecycleState`; `StrategyInstance`; `IStrategy`;
  `StrategyContext`.
- New `TradingBot.ArchitectureTests` additions: `StrategyPluginSandboxTests` (2 tests) explicitly
  proving `Domain.Strategies` has no path to Infrastructure/Persistence/Contracts/Service/Desktop
  or to `System.Net.Http`/`System.Net.WebSockets`/`System.Net.Sockets`.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — no plugin
  *host* (dynamic assembly loading from a plugins folder) exists yet; that infrastructure-touching
  concern, along with the trusted-signer list, is left for stage 35 or a dedicated future stage, not
  invented prematurely here.
- 67 new Domain tests (8 test files) plus 2 new architecture tests, including a genuine sign-then-
  verify round trip with a real ECDSA key pair, a tampered-content-with-original-signature rejection
  test, and full lifecycle transition coverage (including the "second `Validate` call fails closed"
  case). Full solution: 1145 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Building a full `AssemblyLoadContext`-based dynamic plugin loader this stage** — rejected: a
  genuinely separate, substantial feature (untrusted-assembly isolation, reference-list scanning,
  unload semantics) that the stage's objective — contracts, lifecycle, validation, compatibility,
  and access prevention — does not itself require; the structural (project-reference-based)
  prevention this stage delivers is real and testable today without it.
- **Implementing full trusted-signer certificate pinning and rotation now** — rejected: ADR 0002
  already assigned this to stage 35 by name; duplicating it here would pre-empt that stage's actual
  objective and risk producing infrastructure this codebase would need to reconcile or replace
  later.
- **Placing the strategy contract in `Application` (matching the port/adapter pattern used for
  exchange connectivity)** — rejected: `IStrategy` is a plugin SPI implemented by external,
  untrusted code, not an outbound port this codebase's own Infrastructure implements; Domain's
  stronger zero-reference guarantee is the more precise fit, and Domain can already freely
  reference other Domain namespaces (candles, signals, regime) `StrategyContext` needs.
- **Collecting all three `Validate` failure reasons instead of stopping at the first** — rejected
  for this specific check: signature, compatibility, and parameter validity are independent
  prerequisites where the first failure is already sufficient explanation, unlike parameter
  validation's many co-equal, worth-seeing-together violations within one schema.
