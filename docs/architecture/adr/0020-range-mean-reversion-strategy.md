# ADR 0020: Range Mean Reversion Strategy

## Status

Accepted

## Context

Stage 18 delivered the platform's first `IStrategy` (trend following). Stage 19's objective — range
mean reversion with range validation, oscillators, support/resistance, volatility context, and
trending-market safeguards — is the natural complement: a strategy that trades the *opposite*
regime, reusing the same stages 12-17 building blocks in a different combination and requiring no
further changes to `StrategyContext` (unlike stage 18, which needed a new field for multi-timeframe
confirmation).

## Decision

### One trigger, not two — a simpler shape than stage 18's dual pullback/continuation strategy

Stage 18 needed two distinct entry triggers sharing common gates. Range mean reversion has one
natural trigger: an oscillator extreme at a range boundary. `RangeMeanReversionTradePlan` therefore
carries no `SetupType` field the way `TrendFollowingTradePlan` does — an asymmetry between the two
strategies that reflects a genuine difference in what each strategy needs, not an inconsistency.

### "Trending-market safeguard" is a check *independent of* the regime-eligibility check, not a restatement of it

Requiring `MarketRegime.Ranging` already excludes `MarketRegime.Trending` by construction — but
stage 16's regime classifier applies hysteresis (`MarketRegimeTracker`, ADR 0017), meaning a regime
read can lag reality by design. This strategy adds a second, independent check: any confirmed
`BreakOfStructureDetector` break — in *either* direction — within a configurable recent-bars window
vetoes the trade outright, even if the (possibly stale) regime classification still says Ranging. A
break of structure is a leading indicator a range may be failing before the hysteresis-smoothed
regime signal would reflect it. This is the stage's second, genuinely additional safeguard beyond
the first regime check, matching the objective's explicit, separate "trending-market safeguards"
bullet.

### Volatility context does double duty: it validates the range and it sizes the trade

`AverageTrueRange` (stage 12) is used twice, for two different purposes: first to reject a "range"
narrower than `MinimumRangeWidthAtrMultiple` ATRs (a range that thin is indistinguishable from
normal price noise and isn't meaningfully tradeable), and second — only once that validation
passes — to size the stop (just outside the boundary) and to define "near" a boundary
(`ProximityAtrMultiplier` ATRs) for oscillator confirmation. Both uses read the same single ATR
value computed once per evaluation, keeping the two volatility-context requirements
("volatility context" and range validation) coherent rather than using two different volatility
measures for closely related decisions.

### Support/resistance levels are chosen by touch count, not by recency or proximity

`SupportResistanceDetector` (stage 13) can return multiple clustered levels per side; this strategy
picks the level with the highest `TouchCount` on each side — the most-tested, and therefore most
credible, boundary — rather than the nearest one to current price or the most recently formed one.
A boundary tested only once is weaker evidence of a genuine range than one price has repeatedly
respected.

## Consequences

- New `TradingBot.Domain.Strategies.RangeMeanReversion` namespace (2 files):
  `RangeMeanReversionTradePlan`; `RangeMeanReversionStrategy` (implements `IStrategy`, 14
  configurable parameters via stage 17's generic parameter schema).
- No changes to `Domain.Strategies.StrategyContext` or any other stage 12-18 type — this strategy
  needed only the single-timeframe candles, regime classification, and parameter values
  `StrategyContext` already provided.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes, matching
  stage 18's scope shape.
- 14 new Domain tests (2 test files), including hand-derived oscillating candle fixtures (RSI and
  ATR values computed by hand before writing assertions, confirmed by construction to be exact
  mirror images of each other for the buy/sell cases) and a genuine sign-then-lifecycle integration
  test. Full solution: 1174 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Splitting range mean reversion into separate "buy near support" and "sell near resistance"
  strategy classes** — rejected: identical to stage 18's reasoning for keeping one class — every
  gate except the boundary side and RSI direction is shared, and the resulting side is already
  recorded on the produced `TradeIntent`/`RangeMeanReversionTradePlan`.
- **Treating the regime-eligibility check alone as sufficient "trending-market safeguard"** —
  rejected: would ignore that the regime classifier is deliberately hysteresis-smoothed (ADR 0017)
  and can lag a genuine trend emergence by design; an independent, un-smoothed break-of-structure
  check closes that gap.
- **Choosing the nearest support/resistance level to current price instead of the most-touched
  one** — rejected: proximity alone can pick a barely-formed level (a single untested swing) over a
  well-established one further away, which is weaker evidence of a real range boundary.
- **A second, separate volatility measure for range-width validation versus stop/target sizing** —
  rejected: both are fundamentally "how much does this instrument typically move," and using ATR
  consistently for both keeps the strategy's volatility reasoning coherent rather than mixing two
  different notions of volatility for related decisions.
