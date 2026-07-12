# ADR 0021: Breakout and Momentum Strategies

## Status

Accepted

## Context

Stages 18 and 19 covered trending and ranging regimes. Stage 20's objective — breakout, retest, and
momentum entries with compression, volume, relative strength, false-breakout controls, and setup
expiry — targets the third regime `Domain.Regime.MarketRegime` distinguishes: `Breakout` (plus
`Trending`, for a move already underway). This is the most demanding of the three strategies so
far: it needs `PriceAction.BreakoutDetector` (stage 13) not just for its final verdict but for the
specific temporal reasoning "has this breakout's confirmation window actually elapsed within the
data I have," which none of the prior two strategies required.

## Decision

### One strategy evaluates three triggers in priority order (Retest, then Breakout, then Momentum), all behind identical shared gates

Regime eligibility, compression, volume, and relative strength (RSI) are checked exactly once,
before any trigger-specific logic runs — the same "shared gates, then trigger-specific checks"
shape stages 18 and 19 established, extended from two triggers to three. Retest is tried before
plain Breakout because a confirmed breakout that has already survived a pullback is safer evidence
than one that hasn't been tested at all; Momentum is the fallback for a move already well underway
with no fresh qualifying breakout to point to.

### False-breakout control and setup expiry are answered by one careful re-derivation of `BreakoutDetector`'s own confirmation window, not by trusting `IsConfirmed` at face value

`BreakoutDetector.Detect` (stage 13) already classifies each crossing as confirmed or false — but
its own documented behavior is that a breakout too close to the end of the given series "defaults
to confirmed" simply because there's no trailing data yet to contradict it, not because it's
actually been proven durable. `TryFindQualifyingBreakout` re-derives, per candidate breakout,
whether its confirmation window has *genuinely* elapsed (`candidateIndex + confirmationBars <=
candles.Count - 1`) before trusting its `IsConfirmed` value at all — a breakout too recent to have
been properly tested is skipped in favor of an older, already-resolved one (or no breakout trigger
at all). Setup expiry is the same scan's second condition: even a genuinely-confirmed breakout is
only eligible within `SetupExpiryBars` of the most recent candle. Both requirements turn out to be
answered by the same backward scan over `BreakoutDetector`'s output — implemented once, not as two
separate mechanisms.

### Compression is measured on a *prior* window, deliberately excluded from the recent bars being evaluated for a trigger

`ComputeCompressionLevels` computes `Indicators.DonchianChannel` over `candles.Take(candles.Count -
CompressionLookbackBars)` — the compression-era range, not including the bars where the actual
breakout/retest/momentum move happened. Measuring "was this range tight" using a window that
already includes the breakout move itself would be circular (of course the range widened once price
broke out of it); excluding the recent bars keeps the compression check honestly retrospective. The
same computation yields both the pass/fail width check *and* the breakout level itself (the
compression window's own boundary), computed once rather than twice.

### Relative strength reuses RSI directly, leaning on its literal name rather than inventing a parallel measure

"Relative Strength Index" already is a relative-strength measure by name and construction; a
bullish setup requires RSI at or above a configurable threshold (and the mirror for bearish). No
separate rate-of-change-based "relative strength" indicator was introduced — that would duplicate
what RSI already captures. Rate of change is used instead, and only, for the *Momentum* trigger's
own condition (how much has price moved recently), a genuinely distinct question from "is momentum
strong relative to the recent range" that RSI answers for the shared gate.

## Consequences

- New `TradingBot.Domain.Strategies.BreakoutMomentum` namespace (3 files):
  `BreakoutMomentumSetupType` (Retest, Breakout, Momentum); `BreakoutMomentumTradePlan`;
  `BreakoutMomentumStrategy` (implements `IStrategy`, 19 configurable parameters via stage 17's
  generic parameter schema — the largest of the three strategies so far, proportionate to this
  stage naming five distinct sub-requirements rather than four or five loosely related ones).
- No changes to `StrategyContext` or any other stage 12-19 type.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes, matching
  stages 18-19's scope shape.
- 16 new Domain tests (2 test files), including hand-derived candle fixtures for all three trigger
  types (with the exact bar-index arithmetic behind `TryFindQualifyingBreakout`'s "genuinely
  elapsed" check worked out by hand before writing the fixtures) and a genuine sign-then-lifecycle
  integration test. Full solution: 1190 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Trusting `BreakoutSignal.IsConfirmed` directly without re-deriving whether the confirmation
  window had genuinely elapsed** — rejected: would let a breakout in the last one or two bars of
  the series masquerade as "confirmed" purely because `BreakoutDetector` had no trailing data to
  contradict it yet — exactly the false-breakout risk this stage's objective calls out by name.
- **Splitting retest, breakout, and momentum into three separate `IStrategy` implementations** —
  rejected for the same reason stages 18 and 19 kept their two triggers in one class: the shared
  gates (regime, compression, volume, relative strength, risk/edge) are identical across all three,
  and splitting them would triplicate that scaffolding for no behavioral difference beyond what the
  recorded `SetupType` already communicates.
- **Measuring compression over the same window used to detect the breakout itself** — rejected:
  circular — a range that has already broken out is, by definition, no longer "compressed"; the
  check would then always fail (or trivially pass depending on definition), making it meaningless.
- **A separate rate-of-change-based relative-strength indicator instead of reusing RSI** — rejected:
  RSI already is the platform's relative-strength measure (stage 12); introducing a second,
  parallel one for this stage alone would duplicate existing, tested logic for no clear benefit.
