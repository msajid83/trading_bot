# ADR 0019: Trend Following Strategy

## Status

Accepted

## Context

Stage 17 built the strategy plugin contract but shipped no strategy. Stage 18 is the first concrete
`IStrategy` implementation, exercising every layer stages 12-17 built: indicators (EMA, ATR),
price-action structure (`BreakOfStructureDetector`), regime classification, and the plugin
lifecycle. The objective — pullback and continuation entries, regime eligibility, multi-timeframe
confirmation, a lifecycle plan, and expected net edge — requires one genuinely new capability
`StrategyContext` didn't have: a second timeframe's candles to confirm against.

## Decision

### `StrategyContext` gains an optional `HigherTimeframeCandles` field, added as a backward-compatible trailing parameter

Stage 17's `StrategyContext` carried a single timeframe. Multi-timeframe confirmation needs a
second one. Adding it as an optional trailing positional parameter (`IReadOnlyList<Candle>?
HigherTimeframeCandles = null`) is additive: every existing positional construction — including
every stage-17 test — still compiles unchanged, confirmed by re-running the full stage-17 suite
before writing any new code. Missing higher-timeframe data is treated as "confirmation
unavailable," not "check skipped": `TrendFollowingStrategy` proposes no trade at all if it wasn't
supplied, matching this platform's fail-closed handling of missing data everywhere else.

### One strategy class evaluates both pullback and continuation as two independent entry triggers

The objective names two strategies ("pullback and continuation"), but both share every other gate
— regime eligibility, multi-timeframe confirmation, ATR-based risk management, net-edge gating —
identically. Splitting them into two `IStrategy` implementations would duplicate all of that
scaffolding for no behavioral benefit. `TrendFollowingStrategy` instead evaluates pullback first
(cheaper, a single-bar check) and falls back to continuation (a `BreakOfStructureDetector` scan)
only if pullback didn't confirm, recording which one fired in
`TrendFollowingTradePlan.SetupType` and in the resulting `TradeIntent`'s rationale — the two
"strategies" the objective describes are two entry triggers within one cohesive approach, not two
unrelated pieces of code.

### Four independent, all-must-pass gates, each able to veto the whole proposal on its own

1. **Regime eligibility** — `MarketRegime.Trending` with a clear direction and confidence at or
   above a configurable minimum. A confident regime call from stage 16 is treated as a
   precondition, not a hint.
2. **Multi-timeframe confirmation** — a simple, self-contained close-vs-close-N-bars-ago read on
   `HigherTimeframeCandles` must agree with the regime's own direction. This deliberately doesn't
   recompute ADX on the higher timeframe (that would duplicate stage 12's indicator, which this
   strategy doesn't own) — it's a lightweight, independent corroboration, not a second trend
   classifier.
3. **Entry trigger** — pullback (last bar's low/high touched the EMA and closed back in the trend
   direction) or continuation (a confirmed, direction-matching break of structure within the last
   few bars), reusing `Domain.Indicators.ExponentialMovingAverage`/`AverageTrueRange` and
   `Domain.PriceAction.BreakOfStructureDetector` directly rather than reimplementing equivalent
   logic.
4. **Expected net edge** — an ATR-based stop and target's reward, net of an assumed round-trip cost
   (a configurable basis-points parameter — no live order-book slippage estimate is available to
   `StrategyContext`, so this stays a declared assumption, not a computed one), must clear a
   configurable minimum reward-to-risk ratio.

Any single gate failing returns an empty result — no partial, speculative, or "best effort"
proposal ever leaves the strategy.

### "Lifecycle plan" is answered two ways: a per-trade stop/target plan, and genuine stage-17 lifecycle compatibility

`TrendFollowingTradePlan` is the per-trade half: entry, stop, target, estimated cost, net edge, and
reward-to-risk, computed before any `TradeIntent` is built and folded into its `Rationale` (since
`TradeIntent` itself, a stage-02 type, is not modified here — the plan's figures are exposed as
explanatory text, the same "explainable trades" approach `TradeIntent.Rationale`'s own doc comment
already establishes). The strategy-instance half is answered by demonstration rather than
assertion: a dedicated test signs `TrendFollowingStrategy.Manifest` with a real ECDSA key and runs
it through `StrategyInstance.Register` → `Validate` → `Activate`, proving this concrete strategy is
genuinely compatible with stage 17's lifecycle machinery, not merely structurally shaped like it.
`TrendFollowingStrategy.Manifest` itself is left unsigned (`CreateUnsigned`) — as a first-party,
in-repository strategy it isn't loaded as an untrusted external plugin in this stage; a future
runtime/deployment stage that actually loads strategies dynamically is where the platform's own
signing key would be managed and applied.

## Consequences

- New `TradingBot.Domain.Strategies.TrendFollowing` namespace (3 files): `TrendFollowingSetupType`;
  `TrendFollowingTradePlan`; `TrendFollowingStrategy` (implements `IStrategy`, 11 configurable
  parameters via stage 17's generic `StrategyParameterDefinition` schema).
- `Domain.Strategies.StrategyContext` (stage 17) gains one new optional field,
  `HigherTimeframeCandles` — confirmed backward compatible by re-running the full existing test
  suite before adding new tests.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this
  strategy is evaluated directly via `IStrategy.Evaluate` given a caller-constructed
  `StrategyContext`; no runtime host that assembles that context from live candles/signals/regime
  data exists yet, matching stages 12-17's scope shape.
- 15 new Domain tests (2 test files), including hand-derived pullback and continuation candle
  fixtures (EMA/ATR/break-of-structure values computed by hand before writing the assertions) and
  a genuine sign-then-lifecycle integration test. Full solution: 1160 tests passing, 0 warnings, 0
  errors.

## Alternatives Considered

- **Two separate `IStrategy` implementations (`TrendPullbackStrategy`/`TrendContinuationStrategy`)**
  — rejected: every gate except the entry trigger itself is identical between them; separating them
  would duplicate regime/multi-timeframe/risk-management logic for no behavioral difference a
  caller could observe beyond which one produced the intent (already recorded in the rationale).
- **Recomputing ADX on the higher timeframe for multi-timeframe confirmation** — rejected: a
  simpler, independent directional read is sufficient corroboration and avoids this strategy
  reaching back into `Domain.Indicators` for a second, more expensive computation whose result
  would be redundant with what the regime classifier (stage 16) already determined on the primary
  timeframe.
- **Computing estimated round-trip cost from a live order book via `Microstructure.SlippageEstimator`**
  — rejected: `StrategyContext` carries no order-book data, and adding it purely for one strategy's
  cost estimate would be scope creep on the generic contract; a configurable assumed cost is an
  honest, declared simplification instead.
- **Extending `TradeIntent` (stage 02) with explicit stop/target fields instead of folding the plan
  into `Rationale`** — rejected: changing a stage-02 type's shape for one strategy's needs is a
  larger, riskier change than this stage's objective requires; the plan's figures are fully
  explainable as text today, and a future risk/execution stage remains free to introduce a richer
  plan type if multiple strategies converge on needing one.
