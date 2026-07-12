# ADR 0022: Scalping and DCA Strategies, Disabled by Default

## Status

Accepted

## Context

Stages 18-20 delivered three directional strategies that are all, in a real sense, "conventional" —
trend following, range mean reversion, and breakout/momentum are widely practiced, moderate-
frequency approaches. Stage 21's two strategies are qualitatively different in risk shape: scalping
trades very short-term, cost-sensitive edges where a bot without a spread constraint could lose
money on every round trip regardless of directional accuracy, and dollar-cost averaging is a name
frequently (and dangerously) associated with "martingale" position sizing that increases size after
a loss trying to average down. The master prompt's non-negotiable rules don't name either strategy
specifically, but "disabled by default" and "anti-martingale constraints" are this stage's own
explicit, named requirements — the strongest signal in this codebase yet that a feature's *default
inertness* is itself a safety property, not an implementation detail.

## Decision

### "Disabled by default" is a required-off strategy parameter, not a new `StrategyManifest` field

Rather than extend stage 17's `StrategyManifest` with an `IsEnabledByDefault`/`RequiresExplicitEnable`
concept, both strategies declare an ordinary `StrategyParameterDefinition` (`EnableScalping`,
`EnableDca`) of type `Boolean` with `defaultValue: "false"`. `Evaluate`'s very first line reads it
via `StrategyParameterReader.GetBoolean` and returns an empty result immediately if it isn't
explicitly `"true"` — before any other check, even `context.Candles.Count == 0`, runs. This reuses
stage 17's existing parameter-schema-with-defaults machinery exactly as designed rather than adding
a new manifest-level mechanism whose interaction with signing (would the flag need to be part of
the signed content? tamper-evident against whom?) raises questions this stage's actual objective
doesn't require answering. An operator opts a strategy in the same way they'd configure any other
parameter — through `StrategyContext.ParameterValues` — with no new configuration surface to learn.

### `StrategyContext` gains optional order-book fields, the third additive extension since stage 17

Scalping's "strict cost/liquidity" requirement needs real spread and depth data, which no existing
`StrategyContext` field carried. `Bids`/`Asks` (both `IReadOnlyList<OrderBookLevel>?`, matching
`MarketData.OrderBook.Bids`/`Asks`'s own best-price-first convention) are added as two more
backward-compatible optional trailing parameters — re-confirmed against the full existing test
suite before writing any new tests, the same discipline stage 18's `HigherTimeframeCandles`
addition and this ADR series established. `ScalpingStrategy` then computes its net-edge cost from
the *actual* measured spread via `Microstructure.SpreadCalculator`, rather than the assumed
basis-points parameter every prior strategy (stages 18-20) used — a direct, meaningful accuracy
improvement this stage's new context data makes possible for the first time.

### Anti-martingale is structural for DCA, not merely tested

`DollarCostAveragingStrategy`'s entry quantity is always the plan's fixed `EntryQuantity`
parameter. It cannot be otherwise: `StrategyContext` carries no position, fill, or profit/loss
information anywhere in its shape, so there is no data from which the strategy could even attempt
to compute a loss-reactive, escalating size — the martingale pattern this stage's objective
explicitly guards against is not merely avoided by a check, it has no code path to exist through in
the first place. The schedule itself is equally stateless and pre-committed: which rung is "due" is
derived purely from `candles.Count % IntervalBars`, capped by a fixed `MaxPlannedEntries` — a
skipped cycle (data quality or spread too wide) is never made up later, keeping the plan's shape
genuinely fixed in advance rather than adaptively catching up.

### Scalping fails closed on missing order-book data; DCA treats it as optional

The two strategies deliberately diverge here. Scalping's whole premise depends on knowing the real
cost of trading right now — `SpreadCalculator.Calculate` returning `null` (no book data supplied)
is treated the same as a spread that's too wide: no trade. DCA's spread check, by contrast, is
conditionally applied only `if (spread is not null)` — a slower-cadence accumulation plan is far
less latency/liquidity-sensitive than a scalper, and requiring order-book data unconditionally
would make DCA unusable in any context that doesn't happen to supply one, for no proportionate
safety benefit at that trading cadence.

## Consequences

- New `TradingBot.Domain.Strategies.Scalping` namespace (2 files): `ScalpingTradePlan`;
  `ScalpingStrategy` (13 configurable parameters, disabled by default).
- New `TradingBot.Domain.Strategies.DollarCostAveraging` namespace (2 files):
  `DollarCostAveragingTradePlan`; `DollarCostAveragingStrategy` (5 configurable parameters,
  disabled by default).
- `Domain.Strategies.StrategyContext` gains two new optional fields, `Bids`/`Asks` — confirmed
  backward compatible by re-running the full existing test suite before adding new tests.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes, matching
  stages 18-20's scope shape.
- 27 new Domain tests (4 test files), including explicit "disabled by default with no override"
  tests for both strategies (the single most important assertion this stage makes), a hand-derived
  strictly-monotonic RSI fixture for scalping's oversold trigger, and a direct anti-martingale
  assertion (`Evaluate_QuantityIsFixedAcrossEntries_AntiMartingaleCheck`) comparing two DCA rungs'
  quantities for exact equality. Full solution: 1217 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **A new `StrategyManifest.RequiresExplicitEnable` field** — rejected: raises unresolved questions
  about whether the flag should be part of the signed content (and if so, what prevents an operator
  from simply re-signing a modified manifest with their own key, since they already control
  verification key distribution in this stage's scope) that stage 17's existing parameter mechanism
  sidesteps entirely by keeping "enabled" an ordinary, per-evaluation-cycle configuration value.
- **A reactive DCA that increases size after a losing rung** — this is precisely the martingale
  pattern the objective names as something to guard *against*, not implement; rejected outright, not
  merely as a design alternative.
- **Giving DCA access to position/fill data so it could adapt its ladder** — rejected: the entire
  anti-martingale guarantee in this design comes from that data *not* being available; adding it
  would reopen exactly the risk this stage exists to close off, for a "smarter" DCA this stage's
  objective doesn't ask for.
- **Requiring order-book data unconditionally for both strategies** — rejected for DCA specifically:
  its trading cadence (potentially dozens of bars between entries) doesn't carry the same
  liquidity/latency risk scalping does, and a hard requirement would make DCA unusable wherever
  order-book data isn't supplied, for no matching safety benefit at that cadence.
