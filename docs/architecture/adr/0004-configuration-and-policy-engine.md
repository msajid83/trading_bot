# ADR 0004: Configuration and Policy Engine

## Status

Accepted

## Context

Stage 03 requires strongly typed versioned settings, validation, immutable safety ceilings,
profile inheritance, change audit, secret-free import/export, and rollback — all without
enabling unrestricted live trading. The domain model from stage 02 already establishes the
pattern of pure, framework-free types with a validating factory; this stage extends that pattern
to configuration while keeping serialization concerns out of the Domain layer.

## Decision

### Three-layer profile inheritance, resolved by an Application-layer engine

- **`SafetyCeilings`** (Domain) — the absolute, hard-coded upper bounds (max risk-per-trade %,
  max daily loss %, max open positions, max order notional, futures permitted = always false).
  Private constructor, single `Default` static instance: there is no code path that constructs
  an alternate ceiling set at runtime. Raising a ceiling is a source change, not a
  configuration change.
- **Base defaults** — `TradingPolicy.ConservativeDefault(ceilings)`: the safest possible policy
  (Simulation mode, live/futures off, minimal risk limits, zero allowed symbols).
- **Mode profile** — `ModeProfiles.For(mode, ceilings)`: a fixed, code-defined
  `PolicyOverride` per `OperatingMode`. No mode profile ever sets `LiveTradingEnabled`;
  entering a live-capable mode must never, by itself, turn on live trading.
- **User override** — `PolicyOverride`, the only layer an operator actually edits, versioned
  and audited by `TradingBot.Application.Configuration.PolicyEngine`.

`PolicyEngine.Resolve` merges these three layers field-by-field (last non-null wins), then
applies ceiling/cross-field clamping, and finally calls `TradingPolicy.Create` — which should
never throw in normal operation because the engine already clamped everything, but still
validates independently as a defense-in-depth check for any caller that bypasses the engine.

### Clamp in the engine, throw in the domain factory

Two different failure modes needed two different responses:

- A **valid but too-generous** override (e.g. `MaxOpenPositions = 50` against a ceiling of 10)
  is not attacker input or a bug — it is normal operator behavior probing the limit. The engine
  clamps it to the ceiling and reports `EffectiveSettingSource.ClampedForSafety`, so the
  operator can see exactly what happened and why, per docs_governance/07_UI_UX_Standards.md's
  "show effective setting source" requirement.
- A **structurally invalid** value (negative percentage, unparseable symbol) is already
  rejected earlier, at the value object's own `Create` factory (`Percentage`, `Symbol`, etc.),
  before it can ever reach `PolicyOverride`. `TradingPolicy.Create` throwing
  `PolicyValidationException` is reserved for the case where the engine itself has a bug and
  handed it an un-clamped value — this must fail loudly, per the "no silent exception
  swallowing" coding rule, rather than mask a defect in the clamping logic.

### `EffectiveSettingSource` makes "why is this the value" answerable

Every field in `EffectivePolicy` is an `EffectiveSetting<T>` pairing the resolved value with
which layer produced it (`BaseDefault`, `ModeProfile`, `UserOverride`, or `ClampedForSafety`).
This is a direct, structural answer to the UI/UX standard's requirement to show the effective
setting's source — it is not something the UI has to reverse-engineer by diffing layers itself.

### Versioning and rollback never rewrite history

`ConfigurationVersion` only increments; `ConfigurationChangeRecord` is appended, never edited or
removed — the same append-only pattern `StateMachineEntity<TState>.History` established in
stage 02. `PolicyEngine.Rollback(targetVersion, ...)` does not truncate the history back to
`targetVersion`; it looks up that version's `TradingPolicy` snapshot, pins every one of its
fields into a new, fully-saturated `PolicyOverride`, and applies that as a brand-new version
(tagged via `ConfigurationChangeRecord.RolledBackFromVersion`). The audit trail always reads
top-to-bottom as what was in effect and when, including every rollback as its own dated event.

### Import/export operate on the user override layer only, never the full merged policy

Base defaults and mode profiles are fixed in code; there is nothing useful to import or export
about them. `ConfigurationExporter`/`ConfigurationImporter` work on `PolicyOverride` via a
plain, secret-free `PolicyOverrideDto` — primitive-typed fields only, deserialized with
`JsonSerializerOptions.UnmappedMemberHandling = Disallow` so a JSON document carrying any field
the DTO doesn't declare (e.g. an accidentally-pasted API key) is rejected outright, per
docs_governance/05_Security_Standards.md's "hostile-input treatment for imported settings".
`SecretFreeGuard.AssertSecretFree<T>()` runs before every export and reflects over the DTO's
public property names for anything that looks like a credential — belt-and-suspenders against a
future accidental addition of a secret-shaped field to an export DTO, verified by
`SecretFreeGuard_OnATypeWithASecretLikeProperty_Throws`.

### Serialization DTOs stay out of the Domain layer

`PolicyOverrideDto` lives in `TradingBot.Application.Configuration`, not Domain — the Domain's
`PolicyOverride`/`TradingPolicy` types carry no `System.Text.Json` attributes or serialization
awareness. `ConfigurationImporter`/`Exporter` map between the two, keeping the "Domain has zero
dependencies" rule from ADR 0001 intact.

## Consequences

- An operator (or the Windows Service on startup) can hold a fully-resolved, explainable
  `EffectivePolicy` without ever being able to construct one that violates a safety ceiling —
  the type system and the engine's clamping logic make that structurally impossible, not just
  policy.
- Rollback is always safe to call: it can never resurrect a policy that would violate the
  *current* ceilings, because the rollback path still runs through the same
  clamp-then-`TradingPolicy.Create` resolution as any other change.
- `PolicyEngine` holds its version/override/history state in memory only, guarded by a single
  lock (mirroring the concurrency-safety pattern from ADR 0003) — durable persistence of this
  history is stage 06's job, same limitation as `StateMachineEntity.History`.
- Live trading requires two independent, deliberately separate conditions to both be true:
  `OperatingMode` must be `LiveManual`/`LiveAutonomous`, *and* an explicit `UserOverride` must
  set `LiveTradingEnabled = true`. Neither alone is sufficient.

## Alternatives Considered

- **.NET's built-in `IOptions<T>`/`IOptionsMonitor<T>` pattern** — rejected as the primary
  mechanism: it is designed for configuration binding from `IConfiguration` sources (files,
  environment variables) with no built-in concept of safety ceilings, layered profile
  inheritance with per-field source tracking, or an audited version history with rollback. Those
  are exactly this stage's requirements, so a purpose-built engine was more direct than bending
  the generic options pattern to fit. A later stage can still wrap `PolicyEngine` behind
  `IOptionsMonitor<T>` for DI ergonomics without changing this design.
- **Storing PolicyOverride diffs instead of full TradingPolicy snapshots in history** — rejected
  for this stage: diffing is more compact but requires replaying the full layer stack to
  reconstruct any historical state, and reconstruction would silently change if `ModeProfiles`
  or `SafetyCeilings` are ever edited in a later release. Storing the resolved snapshot makes
  every historical entry self-contained and exactly reproducible regardless of later code
  changes.
