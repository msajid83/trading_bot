# ADR 0026: Order Execution State Machine, Testnet

## Status

Accepted

## Context

Every prior stage in the risk pipeline (22-24) produces decisions and recommendations, never an
order. `Orders.Order` (stage 2) already models the full lifecycle — `PendingSubmission →
Submitted → Accepted → PartiallyFilled/Filled`, with `CancelRequested`, `Rejected`, `Expired`, and
`Failed` as the other terminal/near-terminal states — but nothing before this stage ever drove it
against a real exchange. Stage 25 is where that changes, scoped deliberately to Binance Spot
**Testnet only**: "Spot Testnet order submission, deterministic client IDs, market/limit
workflows, partial fills, cancellation, TIF, rejection and unknown-state resolution."

Two structural questions had to be resolved before writing any code. First, `ClientOrderId.NewId()`
(stage 2) generates a random id — useless as an idempotency key for retrying an *ambiguous*
submission, since a retry with a new random id would create a second order rather than
recognizing the first. Second, a REST call to place an order can fail in a way that leaves the
true outcome genuinely unknown (a timeout after the request was sent, but before a response was
received) — this is categorically different from both "the exchange said yes" and "the exchange
said no," and conflating it with either would risk either a duplicate order or an abandoned one.

## Decision

### `ClientOrderId` gains a deterministic factory alongside the existing random one

`ClientOrderId.FromTradeIntent(TradeIntentId, attempt = 0)` derives an id from the approved
intent's own identity (its GUID in `"N"` format, optionally suffixed `-{attempt}` for a genuinely
new resubmission), rather than adding a new type — this keeps every id-generation concern
co-located on the value object that already owns `NewId()` and the format validation both share.
Submitting with the same `intent`/`attempt` pair twice always produces the same id; that is
precisely what lets `OrderExecutionCoordinator`'s unknown-state resolution recognize a retried
query as referring to the same logical order rather than guessing.

### Unknown-state resolution is a distinct third outcome, not folded into success or failure

`IOrderGatewayClient.PlaceOrderAsync` throws one of two categorically different exception types on
failure: `OrderRejectedException` (the exchange responded with a definite 4xx rejection — Order
transitions to `Rejected`) or `Exchange.ExchangeRequestException` (the resilient executor exhausted
retries without a definitive response — the true outcome is unknown).
`OrderExecutionCoordinator.SubmitAsync` only ever calls `Order.MarkSubmissionFailed` after actively
querying the exchange by the order's own deterministic client id
(`IOrderGatewayClient.TryGetOrderAsync`) and confirming it truly has no record of the order — a
`null` result. If that order truly exists (the original request *did* reach the exchange, only the
*response* was lost), the coordinator reconciles the local `Order` to match reality instead of
abandoning it. If the resolution query is *itself* ambiguous, the coordinator does not guess in
either direction — the order is left `Submitted`, available for a later resolution attempt.

### The gateway client has no code path to a production endpoint

`BinanceRestClientOptions.Testnet` (a new sibling to the existing `Default`, which stays pointed
at production for the read-only account/exchange-info clients) hard-codes
`https://testnet.binance.vision`. `BinanceTestnetOrderGatewayClient` is constructed exclusively
against that options instance in `Program.cs`, using its own dedicated vault credential pair
(`BinanceTestnetApiCredentialReader`, separate keys from the mainnet reader) so a testnet key can
never be silently substituted for — or confused with — a production one. No production
`IOrderGatewayClient` implementation is registered anywhere in this codebase; per the master
prompt's "do not enable unrestricted live trading" and "live trading is disabled by default"
rules, there is currently no code path through which this platform can place a real order.

### Order placement lives in a new `Application.Execution` namespace, never on `IAccountClient`

`Account.IAccountClient`'s own doc comment (stage 10) already states it is "deliberately
read-only" and order placement is "never a direct capability exposed on this port." Rather than
weaken that guarantee, `IOrderGatewayClient` is an entirely separate port in a new
`TradingBot.Application.Execution` namespace — the read-only/write-capable boundary between
account data and order execution stays structurally explicit, not just a comment.

### Partial fills are reconciled from two distinct, non-overlapping data sources

An order can fill immediately within its own placement response (`fills` array, real per-fill
price/quantity/commission) — `OrderExecutionCoordinator`'s internal `ApplyAck` records those
directly. Fills that happen *after* placement arrive via the stage 10 user-data stream's
`Account.OrderUpdateEvent` (`executionReport`), which already carries real per-event
price/quantity/commission — `OrderExecutionCoordinator.ApplyOrderUpdate` is the reactive path that
applies those. Binance's bare order-status query (`GET /api/v3/order`, used only for unknown-state
resolution) reports a *cumulative* executed quantity but no commission or per-fill breakdown at
all; rather than fabricate a `Fill` from incomplete data (a synthesized commission/asset would be
invented, not observed), the resolution path deliberately does not attempt fill reconciliation —
only existence and terminal-status reconciliation. Precise fill data only ever comes from a source
that actually reports it.

## Consequences

- `Domain.ValueObjects.ClientOrderId` gains `FromTradeIntent` — additive, `NewId()` unchanged.
- New `TradingBot.Application.Execution` namespace (5 files): `OrderPlacementRequest`,
  `ExchangeOrderFill`, `ExchangeOrderAck`, `OrderRejectedException`, `IOrderGatewayClient`,
  `OrderExecutionCoordinator`.
- New `Infrastructure.Binance` files: `BinanceTestnetOrderGatewayClient`,
  `BinanceTestnetApiCredentialReader`; `BinanceRestClientOptions` gains a `Testnet` static factory
  alongside the existing `Default`.
- `Program.cs`: a second, independently-configured `HttpClient`/`ResilientHttpRequestExecutor`
  pair wired exclusively to `BinanceRestClientOptions.Testnet`, registering
  `IOrderGatewayClient`/`OrderExecutionCoordinator`. The existing mainnet wiring (account,
  exchange-info, market data) is untouched.
- No changes to `Orders.Order` or any other stage 2 type — the existing state machine already had
  every state this stage needed.
- 37 new tests: `ClientOrderIdTests` (determinism, per-attempt distinctness, length bound, range
  validation), `BinanceTestnetOrderGatewayClientTests` (mocked — a real Testnet key/secret would be
  needed to exercise the live API, which this environment cannot obtain safely, per the same
  precedent ADR 0011 established for the mainnet account client; covers market/limit request
  shape, TIF/price inclusion rules, signing, success mapping, rejection, order-not-found vs.
  other-error distinction on query, cancellation), `OrderExecutionCoordinatorTests` (submission,
  deterministic id, intent-not-approved guard, definite rejection, all three unknown-state-
  resolution outcomes, cancellation with its own ambiguous-then-resolved path, reactive fill
  reconciliation via `ApplyOrderUpdate` including a mismatched-client-id failure and an external-
  cancellation two-step transition, and a 25-way concurrent submission test). Full solution: 1340
  tests passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Retrying the placement request itself on an ambiguous failure, rather than querying** —
  rejected: retrying the exact same signed HTTP request risks Binance having already processed the
  first attempt and now seeing a byte-identical duplicate signed request racing it; querying by
  the deterministic client id is the safe way to discover the truth without risking a second
  submission attempt racing the first.
- **Synthesizing a `Fill` from `GET /api/v3/order`'s bare `executedQty` during unknown-state
  resolution** — rejected: that endpoint reports no commission or commission asset at all: any
  `Fill` built from it would contain invented, not observed, data. Deferred entirely to the two
  data sources that actually report real fill data (placement response, user-data stream).
- **Adding order placement directly to `IAccountClient`** — rejected outright: that port's own
  documented contract is read-only, and stage 25's whole purpose is order placement; adding it
  there would silently break a guarantee another part of the codebase already depends on.
- **A single shared `BinanceRestClientOptions` reused for both mainnet reads and testnet order
  placement, distinguished only by which endpoint path is called** — rejected: a single shared
  options/HttpClient pair pointed at production by default is exactly the kind of "one wrong
  parameter away from live trading" risk the master prompt's "do not enable unrestricted live
  trading" rule warns against. Two structurally separate, independently-configured clients make
  that mistake impossible to make by accident.
