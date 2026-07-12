# ADR 0024: Position Sizing and Exposure Engine

## Status

Accepted

## Context

Stage 22's `PreTradeRiskEngine` answers "may this trade happen at all" and evaluates the
`TradeIntent`'s own `RequestedQuantity` as proposed by the strategy. `TradeIntent`'s doc comment
(stage 2) already anticipated a further step: "Final executable size is subject to re-evaluation
by the position sizing engine (stage 23); this is not necessarily what gets submitted." Stage 23
is that step — it answers "how big, safely," independent of whether the trade is approved at all.
Its objective names four sizing methods (fixed, equity-percent, fixed-fractional, volatility) and
five limit categories (portfolio, symbol, quote-asset, correlation, concurrent-position).

The central design question is the same one stage 22 answered for the risk engine: does this
engine belong in `TradingBot.Domain` as a pure computation, or does it need Application/
Infrastructure wiring to reach live equity/exposure data? A second question is specific to this
stage: fixed-fractional and volatility sizing both need a "risk amount" in currency terms, which
requires knowing total account equity — but `Account.AccountSnapshot` holds per-asset balances,
not a single portfolio-equity figure, and converting between assets would require live price data
this stage has no access to.

## Decision

### The engine stays in `TradingBot.Domain`, exactly like `PreTradeRiskEngine`

`Sizing.PositionSizingEngine.Determine(PositionSizingContext) -> PositionSizingResult` takes
every input as data — the approved `TradeIntent`, account equity already expressed in a single
reference currency, policy/ceilings, exchange symbol info, an optional ATR value, an optional
correlation group, and a list of existing exposures — rather than fetching or converting anything
itself. `TradingBot.Domain` still has zero project references. A future Application-layer
evaluation service (computing `EquityQuoteValue` from live balances and prices, and assembling
`ExistingExposure` entries from live positions) is out of this stage's scope, matching the exact
boundary ADR 0023 drew for the risk engine one stage earlier.

### Equity and existing exposures are pre-converted to one reference currency by the caller

Rather than build a cross-asset valuation subsystem (which would need live price feeds — an
Infrastructure concern well outside "position sizing"), `PositionSizingContext.EquityQuoteValue`
and every `ExistingExposure.NotionalValue` are simply assumed, by documented contract, to already
be expressed in the same reference currency. This keeps the engine a pure function over already-
normalized numbers, consistent with how `Microstructure.SlippageEstimator` and
`Risk.PreTradeRiskEngine` both operate on already-fetched order-book/account data rather than
fetching it.

### Every sizing method feeds one universal capping pipeline

`Determine` computes a starting quantity from exactly one of the four named methods, then runs
every method's result through the same sequence regardless of which method produced it: never
exceed the strategy's own `RequestedQuantity`, cap to `Configuration.SafetyCeilings.MaxOrderNotional`
and `TradingPolicy.MaxOrderNotional`, cap to portfolio/symbol/quote-asset/correlation exposure
headroom (in that order), enforce the concurrent-open-position limit, then round to the exchange's
lot-size step and validate against its notional filter. This mirrors `PreTradeRiskEngine`'s "every
check always runs" discipline in spirit — no method gets to bypass a limit merely because it
produced a smaller number to begin with.

### Exposure limits are optional and unenforced when absent; missing method inputs fail closed

The four percentage-based exposure limits on `PositionSizingParameters`
(`MaxPortfolioExposurePercent` through `MaxCorrelatedExposurePercent`) are all nullable — an
unconfigured limit is simply not applied, the same permissive-by-default reasoning ADR 0023 used
for `Risk.TradingSchedule`. By contrast, a *configured* limit whose required data is missing fails
closed: the quote-asset limit rejects outright if `ExchangeSymbolInfo` wasn't supplied (there is no
way to know which quote asset the trade belongs to), and fixed-fractional/volatility sizing reject
outright if the intent has no `StopLossPrice` or no ATR value was supplied, respectively — per the
master prompt's "missing, stale, conflicting or delayed data must fail closed" rule.

### The concurrent-position limit only blocks genuinely new symbols

Adding to an already-open position in the same symbol does not consume a "concurrent position"
slot — only opening a symbol with no existing exposure entry does. This matches how
`Positions.Position.Increase` already models "adding to" versus "opening" a position, and avoids
the perverse outcome of a strategy being unable to scale into its own existing position purely
because the position-count ceiling was reached by *other* symbols.

### Sizing does not touch `TradeIntent`'s state machine

Unlike `PreTradeRiskEngine`, which drives `TradeIntent` through `SubmitForRiskEvaluation` →
`Approve`/`Reject` because approval *is* the intent's fate, `PositionSizingEngine` only computes an
execution-quantity recommendation — it does not mutate the intent at all. `TradeIntent`'s
transition table has no dedicated "sized" state, and inventing one is not asked for by this
stage's objective; the master prompt's "implement only this stage" rule argues against adding
state-machine surface area a later stage (execution, 25) may define more appropriately once it
knows exactly how a sized-but-not-yet-submitted intent should be tracked.

## Consequences

- New `TradingBot.Domain.Sizing` namespace (6 files): `PositionSizingMethod`,
  `PositionSizingParameters`, `ExistingExposure`, `PositionSizingContext`, `PositionSizingResult`,
  `PositionSizingEngine`.
- No changes to `TradeIntent`, `Risk.*`, or any stage 2-22 type.
- No Application, Infrastructure, Persistence, Contracts, Service, or Desktop changes — this stage
  delivers the sizing engine only, matching stage 22's scope shape.
- 25 new Domain tests (`PositionSizingEngineTests`): one normal/boundary case per sizing method,
  one failure case per missing-input scenario, one pass/reject pair per exposure limit (including
  the "no correlation group assigned means the limit does not apply" case), the concurrent-position
  new-symbol-vs-existing-symbol distinction, exchange lot-size rounding (including a real bug caught
  during test-writing: the engine was recording a "rounded" explanation even when the lot-size step
  was zero/unrestricted and nothing actually changed — fixed to compare before/after and only report
  rounding that had an effect), a recovery test (a rejection does not corrupt subsequent calls —
  expected of a pure static engine, but verified rather than assumed), and a 50-way concurrent
  determinism test. Full solution: 1281 tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Computing equity from `AccountSnapshot.Balances` directly, converting every asset to a
  reference currency internally** — rejected: this requires live cross-asset price data, an
  Infrastructure concern this Domain-layer stage has no access to and the objective does not ask
  this stage to acquire. Pushed to the future Application-layer caller, consistent with every
  Domain-layer sizing/risk input to date.
- **Rejecting the whole trade the instant any exposure limit's headroom is exceeded, rather than
  capping the quantity down** — rejected for the four percentage limits: a position sizing engine's
  job is to right-size a trade, not merely gate it (that is the risk engine's job); capping to
  available headroom lets a strategy still participate at a smaller, safe size rather than being
  shut out entirely whenever a portfolio is near a soft limit. The concurrent-position limit is the
  one deliberate exception — a position *count* cannot be partially satisfied, so it either allows
  or rejects, never caps.
- **A single flat "max exposure" limit instead of four separate categories** — rejected: the
  objective explicitly names portfolio, symbol, quote-asset, and correlation as four distinct
  categories, and collapsing them would prevent an operator from expressing, for example, "no more
  than 5% correlated to majors" independently of "no more than 15% in any one symbol."
