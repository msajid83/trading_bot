# ADR 0039: Optional USDS-M Futures Foundation

## Status

Accepted

## Context

Stage 38's objective — "Add Futures Testnet adapters, mark/index price, funding, open interest,
margin/position-mode validation, isolated default and hard gating" — is explicitly marked
`Optional` in its own filename. Investigating the repository first (the same discipline every
prior stage in this session has followed) found: `Configuration.SafetyCeilings.
FuturesTradingPermitted` has been hard-coded `false` since stage 02, its own doc comment already
stating "prohibited until a future stage (38/39) explicitly implements and approves it";
`Configuration.TradingPolicy.Validate` independently re-checks the same invariant on every policy
construction; and `Configuration.PolicyEngine.Resolve` unconditionally clamps any attempted
override back to the ceiling. No futures-specific code — no REST client, no market-data type, no
margin/position-mode concept — existed anywhere before this stage. `docs_governance/` is silent on
futures specifics; the only textual authority is the master prompt's one-line "Futures remain
disabled until separately approved" rule, which this stage's own "hard gating" language exists to
honor, not relax.

## Decision

### This stage adds read-only market-data/account adapters only — no order-execution path

The objective's five nouns ("adapters," "mark/index price," "funding," "open interest,"
"margin/position-mode validation") are all either read-only market data or read-only account
introspection. Nothing in the objective asks for an order-placement gateway, and building one
would directly contradict "isolated default and hard gating" and the master prompt's disabled-until-
approved rule for a stage explicitly marked optional. Stage 38 therefore adds exactly four read
adapters (exchange info, mark/index price + funding-in-effect, funding-rate history, open
interest) and one signed account-read adapter (account/position snapshot + position-mode setting)
— the exact futures analog of what stage 09–11 built for spot, with zero write capability anywhere.

### New `Domain.Futures` types reuse existing shapes wherever the wire format is identical, and stand alone where it is not

`FuturesExchangeInformation`/`FuturesSymbolInfo` reuse `Exchange.RateLimitRule`,
`Exchange.SymbolTradingStatus`, `Exchange.PriceFilter`, and `Exchange.LotSizeFilter` as-is — futures'
`PRICE_FILTER`/`LOT_SIZE`/rate-limit declarations are wire-identical to spot's. `LotSizeFilter` is
reused a second time for futures' separate `MARKET_LOT_SIZE` filter (same three-field shape, no
spot equivalent). `FuturesPosition.PositionSide` reuses `Positions.PositionSide` (established in
stage 26) as a nullable field rather than inventing a third "Both" enum member — Binance reports a
fixed `"BOTH"` sentinel for one-way mode (this platform's only permitted mode), so `null` represents
that sentinel and `PositionAmt`'s sign carries the actual direction. Everywhere the futures API
genuinely diverges from spot — mark/index price, funding rate, open interest, margin balances,
position mode — got its own new record (`MarkPriceSample`, `FundingRateEvent`,
`OpenInterestSample`, `FuturesAccountSnapshot`), since extending `Account.AccountSnapshot`/
`AccountBalance` with margin-only concepts (margin ratio, wallet vs. margin balance, unrealized
PnL, isolated margin) would misrepresent that type's own doc-comment-anchored `GET /api/v3/account`
contract.

### `FuturesTradingGateEvaluator`: the objective's "hard gating" made concrete and testable

Three independent conditions, collected via the same "report every violation, not just the first"
discipline `Risk.PreTradeRiskEngine`/`Validation.PromotionGate` already established: (1)
`SafetyCeilings.FuturesTradingPermitted` (always `false` today — unchanged by this stage), (2) the
account's `PositionMode` must be `OneWay` (this platform's only permitted mode, since no existing
`Domain.Risk`/`Domain.Sizing` engine reasons about simultaneous long/short positions on one symbol),
and (3) every open position's `MarginType` must be `Isolated` (so one position's losses can never
draw down margin backing an unrelated position — the objective's "isolated default"). No production
code path calls this evaluator yet, since no futures order-execution coordinator exists; it stands
as the checkpoint a future, separately-approved stage's execution path must call before ever
submitting a futures order — the same role `TradeIntentState.Approved` already plays as a mandatory
precondition inside `Execution.OrderExecutionCoordinator.SubmitAsync`.
`Application.Futures.FuturesTradingGateService` orchestrates fetching the live evidence (position
mode + open positions, via `IFuturesAccountClient`) and combining it with the ceiling — the same
"orchestrate the pure Domain evaluator, never re-implement its logic" pattern
`LiveGating.RolloutReadinessService` (stage 37) already established.

### `BinanceRestClientOptions.FuturesTestnet`: a third static instance, Testnet-only, no mainnet futures configuration anywhere

Mirroring `Default` (spot mainnet) and `Testnet` (Spot Testnet), a third static instance points
exclusively at `https://testnet.binancefuture.com`. No `FuturesDefault`/mainnet-futures instance
exists anywhere in this codebase — the same "no production order-placement configuration exists"
discipline stage 25 established for spot order execution, applied here to the entire futures
surface rather than just order placement, since this whole stage is explicitly foundation-only.
`BinanceFuturesTestnetApiCredentialReader` uses its own vault key pair
(`BinanceFuturesTestnetApiKey`/`...Secret`), deliberately distinct from both spot credential
readers — Binance issues Futures Testnet credentials independently, and conflating vault keys
across the three credential pairs (mainnet spot, Spot Testnet, Futures Testnet) would risk a
misconfigured deployment silently using the wrong exchange's keys.

### Program.cs: a shared, lazily-constructed executor across four futures clients, not four separate ones

`ResilientHttpRequestExecutor`/`BinanceRestClientOptions` cannot be registered as unkeyed DI
singletons a second time (the mainnet spot registration already claims those types) — the existing
codebase's answer to this, established by stage 25's Spot Testnet order-gateway wiring, is manual
construction inside a factory lambda rather than a second `AddSingleton<T>()`. Stage 38 needed four
futures clients sharing one executor/HttpClient pair, not stage 25's single client, so a
memoizing local function (`GetBinanceFuturesTestnetExecutor`) captures and lazily builds the shared
executor once, on first resolution, then every futures client factory lambda calls it — avoiding
either four redundant executor instances or a departure into keyed DI this codebase doesn't use
anywhere else.

## Consequences

- New `Domain.Futures`: `MarginType`, `PositionMode`, `FuturesSymbolInfo`,
  `FuturesExchangeInformation`, `MarkPriceSample`, `FundingRateEvent`, `OpenInterestSample`,
  `FuturesPosition`, `FuturesAccountSnapshot`, `FuturesTradingGateResult`,
  `FuturesTradingGateEvaluator`.
- New `Application.Futures`: `IFuturesExchangeInfoClient`, `IFuturesMarkPriceClient`,
  `IFuturesFundingRateClient`, `IFuturesOpenInterestClient`, `IFuturesAccountClient`,
  `FuturesTradingGateService`.
- New `Infrastructure.Binance`: `BinanceFuturesTestnetApiCredentialReader`,
  `BinanceFuturesExchangeInfoClient`, `BinanceFuturesMarkPriceClient`,
  `BinanceFuturesFundingRateClient`, `BinanceFuturesOpenInterestClient`,
  `BinanceFuturesAccountClient`; `BinanceRestClientOptions.FuturesTestnet` added.
- `Service/Program.cs`: five new read-only client registrations plus `FuturesTradingGateService`,
  all pointed exclusively at `BinanceRestClientOptions.FuturesTestnet`; `SafetyCeilings` registered
  as a DI singleton for the first time (previously only referenced directly via `.Default`).
  No futures order-execution client, coordinator, or gateway interface is registered anywhere.
- No changes to `SafetyCeilings.FuturesTradingPermitted` (still hard-coded `false`), `TradingPolicy`,
  or `PolicyEngine` — the existing three-layer clamp from stage 02/06 needed no modification.
- 68 new tests across Domain (44), Application (5), and Infrastructure (19)
  covering normal/boundary/failure/concurrency paths for every new value object, the gate
  evaluator, the orchestrating service, and all five Binance client adapters against a scripted
  `FakeHttpMessageHandler` (a real Futures Testnet API key/secret is needed to exercise the live
  API, which this environment has no way to obtain safely, per ADR 0011's precedent). Full
  solution: 1,964 tests passing, 0 warnings, 0 errors; `TradingBot.ArchitectureTests` unchanged at
  9 tests (no new layering violations).

## Alternatives Considered

- **Building a futures order-execution gateway/coordinator alongside the read adapters** —
  rejected: the objective names read-only concepts only, this stage is explicitly optional/
  foundation, and the master prompt requires futures trading to stay disabled until *separately*
  approved — a stage building both the foundation and the execution path in one pass would
  conflate "foundation" with "approval."
- **Extending `Account.AccountSnapshot`/`AccountBalance` with futures-only fields instead of new
  types** — rejected: margin ratio, wallet-vs-margin balance, and unrealized PnL have no spot
  analog; extending the spot type would misrepresent its `GET /api/v3/account`-anchored contract
  and force every existing spot consumer to reason about fields that are always meaningless for
  them.
- **A third `PositionSide.Both` enum member instead of a nullable `Positions.PositionSide`** —
  rejected: reusing the existing two-value enum as nullable communicates "no real side, one-way
  mode's sentinel" more precisely than adding a value that would be meaningless outside futures
  hedge-mode reporting, and avoids widening a type stage 26 already established for spot positions.
- **Registering a second unkeyed `ResilientHttpRequestExecutor`/`BinanceRestClientOptions` DI
  singleton for futures** — rejected: the DI container cannot disambiguate a second registration of
  the same closed type without keyed services, which this codebase doesn't use anywhere; the
  existing manual-construction-in-a-factory-lambda idiom (stage 25) was extended with a memoizing
  local function instead.
- **A `FuturesDefault` mainnet options instance "for completeness"** — rejected: no other stage's
  options type provides a mainnet configuration for a not-yet-approved execution path (spot order
  execution itself only has a Testnet options instance); adding one would be dead configuration at
  best and an accidental production target at worst.
