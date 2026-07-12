# ADR 0009: Binance Public REST Integration

## Status

Accepted

## Context

Stage 08 gives the platform its first connection to the outside trading world: Binance's public
(unauthenticated) Spot REST surface — server time, exchange/symbol metadata, and declared rate
limits — with resilient request handling. Nothing here places an order or touches an API key;
stage 09 (public WebSocket market data) and stage 10 (private/signed account REST) are explicitly
separate stages, so this ADR's scope is deliberately narrow: read-only, public, unauthenticated
data.

## Decision

### Filters and rate-limit vocabulary are validated strings, not closed enums

`SymbolTradingStatus` and `RateLimitRule.RateLimitType`/`Interval` wrap validated strings rather
than C# enums. Binance can introduce a new symbol status or rate-limit type at any time; a closed
enum would throw on deserializing a value this codebase doesn't yet recognize, which is exactly
backwards for data the platform should keep reporting faithfully even when it doesn't fully
understand every value. This is the same "no hard-coded exchange filters" principle from the
master prompt's coding rules, applied to vocabulary as well as numeric filter values.

### `exchangeInfo`'s `filters` array is parsed by `filterType`, not a fixed shape — and an
### unmappable symbol is skipped, not fatal

`BinanceExchangeInfoClient` reads each symbol's `filters` array as untyped `JsonElement`s and
switches on `filterType`, mapping `PRICE_FILTER`/`LOT_SIZE`/`NOTIONAL` (and the legacy
`MIN_NOTIONAL`, used only when `NOTIONAL` is absent) into `PriceFilter`/`LotSizeFilter`/
`NotionalFilter`. An unrecognized filter type is silently skipped rather than failing the whole
symbol.

The real Binance API surfaced a case this design didn't originally anticipate: the live
`exchangeInfo` response includes at least one non-alphanumeric, evidently promotional symbol name
that doesn't fit the platform's `Symbol`/`Asset` value objects (see "Bugs found" below). The fix
generalizes the same principle one level up — `GetExchangeInfoAsync` now maps each symbol inside a
try/catch, logging and skipping any symbol whose own identity fields fail Domain validation,
rather than letting one anomalous entry in a ~2000-symbol response take down the entire call.
"Fail closed" governs *trading decisions* made on missing/stale/conflicting data; it does not mean
one cosmetically malformed catalog entry should prevent every other, genuinely valid symbol from
being usable.

### Resilience is hand-rolled, not Polly

`ResilientHttpRequestExecutor` implements bounded retry with exponential backoff (base delay,
doubling per attempt, capped, plus ±20% jitter), honors the standard `Retry-After` header, and
treats HTTP 429 ("too many requests") and HTTP 418 ("IP auto-banned") as first-class rate-limit
signals distinct from a generic 5xx retry. This is hand-rolled rather than pulling in Polly: the
whole policy is under 150 lines, the codebase already hand-rolls comparable resilience/lifecycle
logic elsewhere (named-pipe accept loops, single-instance guards) rather than reaching for a
library, and a dedicated dependency isn't earning its complexity for one bounded-retry policy.
Every attempt is capped by `BinanceRestClientOptions.MaxAttempts`; exhausting retries always
throws a typed exception (`ExchangeRequestException` or, for rate-limit signals,
`ExchangeRateLimitExceededException` carrying `IsBanned` and the observed `RetryAfter`) rather than
returning a failed response for the caller to remember to check.

### Rate-limit usage is captured generically, by header name

`ResilientHttpRequestExecutor` reads every `X-MBX-*` response header (not a fixed list like just
`X-MBX-USED-WEIGHT-1M`) into a `RateLimitUsageSnapshot`, stored in `RateLimitUsageTracker` — the
same "concrete holder for the latest observed value" pattern as stage 07's `HeartbeatTracker`/
`ResourceSnapshotTracker`. Binance varies which headers appear by endpoint and can add new ones;
capturing generically means this doesn't need to change when that happens.

### Clock drift: the first real reading for an existing pause/halt trigger

`ExchangeTimeSample.EstimatedDriftMilliseconds` compares Binance's reported server time against
the *midpoint* of the local request-sent and response-received timestamps — the same NTP-style
offset estimation, which cancels out most one-way network latency rather than comparing against
either endpoint alone. `ExchangeClockDriftReadinessCheck` plugs this into stage 07's
`IReadinessCheck` framework, giving docs_governance/09_Operational_Safety_Policy.md's "clock
drift" pause/halt trigger a real, continuously-sampled data source for the first time. It calls
only the cheap `/api/v3/time` endpoint (never the large `exchangeInfo` payload) since readiness
checks run on every IPC health request. Thresholds (1s degraded, 5s unhealthy) are chosen against
Binance's documented 5-second `recvWindow` ceiling for signed requests — relevant starting at
stage 10, not yet exercised by anything today.

## Bugs found and fixed while building and verifying this stage

Both were caught the same way as every prior stage's real bugs: by running real tests against a
real external resource, not by anticipating them in advance.

1. **A live Binance symbol breaks `Symbol.Create`/`Asset.Create` validation.** The real-API
   integration test `BinanceExchangeInfoClientTests` (docs_governance/06_Test_Strategy.md's
   "integration" category, exercised against the actual public production endpoint — no API key,
   no trading risk, the same "use the real thing" philosophy as this project's real DPAPI, SQLite,
   and named-pipe tests) failed with `'币安人生USDT' is not a valid symbol`. At least one entry in
   the live `exchangeInfo` response is a promotional/non-tradeable listing whose `symbol`/
   `baseAsset` fields contain non-alphanumeric characters, which the platform's `Symbol`/`Asset`
   value objects correctly reject. The original mapping used `dto.Symbols.Select(MapSymbol)`,
   letting one failure abort the whole response. Fixed by mapping symbols in a loop with a
   per-symbol try/catch, logging and skipping anything that fails Domain validation
   (`BinanceExchangeInfoClientMappingTests` pins this behavior with a scripted response containing
   both a valid and an intentionally malformed symbol, since the real API's exact anomalous
   entries aren't guaranteed stable across test runs).
2. **An unused constructor parameter caught by the analyzer, not a runtime bug.**
   `BinanceExchangeInfoClient` initially took a `TimeProvider` it never used (server time comes
   from the response body's own `serverTime` field, not the local clock) — `CS9113` caught this at
   build time before it shipped. Removed the parameter rather than suppress the warning.

## Consequences

- New `TradingBot.Domain.Exchange` namespace: `SymbolTradingStatus`, `PriceFilter`,
  `LotSizeFilter`, `NotionalFilter`, `ExchangeSymbolInfo`, `RateLimitRule`, `ExchangeInformation`,
  `ExchangeTimeSample`, `RateLimitHeaderReading`, `RateLimitUsageSnapshot` — all pure, validated
  value types with no HTTP or JSON knowledge.
- New `TradingBot.Application.Exchange` namespace: `IExchangeTimeClient`/`IExchangeInfoClient`
  (ports), `ExchangeRequestException`/`ExchangeRateLimitExceededException`,
  `RateLimitUsageTracker`.
- New `TradingBot.Infrastructure.Binance` namespace: `BinanceRestClientOptions`,
  `ResilientHttpRequestExecutor`, `BinanceExchangeTimeClient`, `BinanceExchangeInfoClient`,
  `ExchangeClockDriftReadinessCheck` — the only stage-08 type that touches another layer's
  extension point, registered alongside stage 07's `DatabaseReadinessCheck`/
  `DiskSpaceReadinessCheck` in the same `IReadinessCheck` collection.
- `Microsoft.Extensions.Logging.Abstractions` added to `TradingBot.Infrastructure` — the standard
  `ILogger<T>` abstraction, not a commitment to any specific provider; resolved via DI to whatever
  the Service composition root wired up (Serilog, stage 07), so retry/skip events are fully
  observable (with redaction/correlation enrichment) with zero extra plumbing.
- Manually verified end to end: the built Service's health IPC response includes a working
  `ExchangeClockDrift` readiness check reporting a real, Healthy ~190ms drift measured against the
  live Binance server, alongside the existing Database/DiskSpace checks.
- 61 new Domain tests, 30 new Infrastructure tests (unit tests against a fake `HttpMessageHandler`
  for retry/backoff/rate-limit/cancellation/transport-failure behavior, plus real-network
  integration tests against the live Binance API for both endpoints). Full solution: 535 tests
  passing, 0 warnings, 0 errors.

## Alternatives Considered

- **Polly for retry/backoff** — rejected: the hand-rolled policy is small, fully covers the
  required behavior (bounded attempts, 429/418 handling, `Retry-After`, jitter), and matches this
  codebase's existing preference for small hand-rolled resilience logic over an added dependency.
- **A closed C# enum for symbol status / rate-limit type/interval** — rejected: would throw on any
  value the exchange adds that this codebase doesn't yet know about; a validated string preserves
  and reports unknown values faithfully instead.
- **Failing the entire `exchangeInfo` call on any single unmappable symbol** — rejected after the
  real-API test caught exactly this case; skipping-and-logging one anomalous entry serves the
  ~2000 genuinely valid symbols far better than discarding all of them.
- **Persisting `CorrelationId` from the IPC layer or `RateLimitUsageTracker` into the audit log or
  database** — out of scope for this stage; both are in-memory-only observability aids for now,
  consistent with stage 07's same choice for correlation IDs.
