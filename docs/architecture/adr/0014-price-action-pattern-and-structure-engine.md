# ADR 0014: Price Action Pattern and Structure Engine

## Status

Accepted

## Context

Stage 12 gave the platform a technical indicator library. Stage 13's objective is a complementary
but structurally different toolkit: swing structure, support/resistance, break of structure,
channels, candlestick/chart patterns, divergence, and breakout/false-breakout detection — the
"price action" side of technical analysis, which reasons about geometric shape and market structure
rather than smoothed numeric series. Like stage 12, every one of these is a pure function over an
already-fetched `Candle` series (and, for divergence, an `Indicators.IndicatorPoint` oscillator
series) with no I/O, so the whole stage lives in a new `Domain.PriceAction` namespace with no
Application/Infrastructure/Service changes — the same scope shape ADR 0013 established.

The one genuinely new risk this stage introduces, that stage 12's indicators never faced, is
**look-ahead bias**: a swing high or low is only knowable once both its left and right comparison
windows exist, meaning a candle at index `i` can't be confirmed as a swing until `i + lookback`
candles have arrived. A detector built carelessly on top of a swing list computed over a whole
static array could accidentally use a swing's price before it would have been knowable in a live
feed — a subtle, serious correctness bug for a trading system explicitly required to be
"explainable, auditable, and resilient." Avoiding this was the central design concern of this
stage.

## Decision

### `SwingPoint`/`SwingPointDetector` is the one foundational primitive everything else builds on

A fractal swing high/low (a candle whose high/low is strictly the most extreme within `lookback`
bars on both sides) is the common building block for support/resistance, break of structure,
channels, chart patterns, and divergence. `SwingPointDetector.Detect` is explicitly documented as
reporting every swing in a static array regardless of when it would have become knowable live —
the responsibility for respecting confirmation timing is pushed to each specific consumer that
actually needs it (only `BreakOfStructureDetector` does; the others operate on the swing list as a
completed historical fact, which is the correct mode for retrospective S/R clustering, channel
fitting, and pattern/divergence detection over a closed period).

### `BreakOfStructureDetector` explicitly computes each swing's confirmation index and defers to it

Rather than apply a swing level from the moment `SwingPointDetector` reports it, the detector maps
each swing's originating candle index (via a `Timestamp → index` lookup built from the candle
series) forward by `lookback` to get the index at which that swing genuinely becomes knowable, and
only starts checking closes against that level from that index onward. A regression test
(`Detect_DoesNotUseALevelBeforeItsConfirmationIndex...`) constructs a series where a candle closes
below an eventual swing low's price *before* that swing's confirmation index and asserts no break
is reported — this is the test that would catch the exact bug this design avoids: naively using
`indexByTimestamp[swing.Timestamp]` instead of `indexByTimestamp[swing.Timestamp] + lookback`.

### Chart and candlestick patterns report structural matches; "confirmation" is a separate, explicit signal

`ChartPatternMatch.ConfirmedAtUtc` is nullable — a double top/bottom or head-and-shoulders shape
match is reported the moment the swing geometry is found, but `ConfirmedAtUtc` stays `null` until a
later candle in the given series actually closes through the neckline. This mirrors how a chartist
treats an unconfirmed pattern as tentative, and gives a caller the choice of acting on the
structural candidate early (higher risk, earlier signal) or waiting for confirmation (lower risk,
later signal) rather than this library making that call unilaterally.

### Hammer/HangingMan and InvertedHammer/ShootingStar use real trend context, not geometry alone

These two pattern pairs are geometrically identical shapes (small body near the top or bottom of
the range, one long opposing wick) that differ only in which prior trend they follow — a hammer
after a downtrend is bullish, the same shape after an uptrend is a bearish hanging man. A detector
that ignored trend context could not tell them apart at all, which would make half of this
platform's candlestick catalog silently wrong. `CandlestickPatternDetector` reads trend context
from a simple average-close comparison over `trendLookback` preceding bars — legitimate,
lightweight added complexity that materially improves correctness, not scope creep.

### Candlestick and chart-pattern detection deliberately allow multiple matches per candle

Neither detector picks "the one best pattern" per candle/timestamp; every geometric match is
reported. A candle whose body sits exactly at the top of its range with a long lower wick
legitimately satisfies both the Doji small-body threshold and the Hammer shape simultaneously — real
market behavior, not an implementation bug (the test suite specifically documents this in
`Detect_HammerShapeAfterDowntrend_ReportsBullishHammer`'s comment). A caller wanting a single
"most significant" pattern per candle can apply its own priority ordering on top of this library's
complete result set.

### `ChannelDetector` fits swing highs/lows by least squares against candle index, not raw timestamp

Fitting against 0-based position within the input series (rather than millisecond timestamps) keeps
the regression arithmetic in small, decimal-precision-friendly numbers and made it possible to
construct exact, hand-verified test cases (a perfectly linear zigzag with slope exactly 1).
Parallelism is checked as a relative tolerance against the steeper of the two fitted slopes — an
absolute tolerance would behave inconsistently across symbols at wildly different price scales.

### `BreakoutDetector` is a stateless crossing detector; a reversal is itself a new, separate breakout

The detector tracks only "was the last close above or below the level" and reports every crossing.
A "false breakout" followed by price reversing back through the level is, from this detector's
perspective, correctly two separate events: the original (unconfirmed) breakout and a new crossing
in the opposite direction. This was confirmed by the test suite itself — an initial test asserting
"exactly one breakout" for a reversal scenario was wrong; the corrected tests isolate and assert
on the specific breakout under test by direction rather than assuming crossing count.

## Consequences

- New `TradingBot.Domain.PriceAction` namespace (25 files): `SwingPoint`/`SwingPointType`/
  `SwingPointDetector`; `SupportResistanceLevel`/`SupportResistanceKind`/`SupportResistanceDetector`;
  `StructureBreak`/`BreakOfStructureDirection`/`BreakOfStructureDetector`; `PriceChannel`/
  `ChannelDirection`/`ChannelDetector`; `CandlestickPatternMatch`/`CandlestickPatternKind`/
  `PatternBias`/`CandlestickPatternDetector`; `ChartPatternMatch`/`ChartPatternKind`/
  `ChartPatternDetector`; `DivergenceSignal`/`DivergenceType`/`DivergenceDetector`;
  `BreakoutSignal`/`BreakoutDirection`/`BreakoutDetector`.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — purely a
  Domain-layer computation library, same scope shape as stage 12.
- 62 new Domain tests (8 test files), including a dedicated look-ahead-bias regression test for
  `BreakOfStructureDetector` and hand-verified exact-value tests for `SupportResistanceDetector`
  clustering and `ChannelDetector`'s least-squares fit. Full solution: 928 tests passing, 0
  warnings, 0 errors.

## Alternatives Considered

- **Computing "confirmed" swings once inside `SwingPointDetector` itself, keyed by a live-vs-static
  mode flag** — rejected: conflates two genuinely different use cases (retrospective analysis over
  a closed period vs. a live-feed-safe consumer) into one method with a behavior-changing flag,
  which is exactly the kind of hidden-mode API surface this codebase avoids elsewhere. Pushing
  confirmation-awareness to the one consumer that needs it (`BreakOfStructureDetector`) is simpler
  and keeps `SwingPointDetector` itself unambiguous.
- **Ignoring trend context for Hammer/HangingMan and InvertedHammer/ShootingStar, treating them as
  geometry-only with a Neutral bias** — rejected: these four pattern names exist specifically
  because of their trend-context-dependent bullish/bearish implications; reporting them without
  that context would produce a catalog that looks complete but says nothing useful about direction.
- **A single "best match" per candle for candlestick/chart patterns** — rejected: arbitrarily
  picking one match discards real information (a candle can validly exhibit more than one
  recognized shape) and would require an unprincipled priority ranking across pattern kinds that
  this library has no basis to assert.
- **An absolute price tolerance for `ChannelDetector`'s parallelism check** — rejected: an absolute
  slope-difference threshold would behave inconsistently across symbols at very different price
  scales (a BTC channel vs. a low-priced altcoin channel); a relative tolerance against the
  steeper line's own magnitude scales correctly regardless of price level.
