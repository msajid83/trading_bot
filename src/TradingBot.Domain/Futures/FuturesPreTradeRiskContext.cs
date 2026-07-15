using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Futures;

/// <summary>
/// Everything <see cref="FuturesPreTradeRiskEngine"/> needs to evaluate one
/// <see cref="FuturesOrderRequest"/> — the futures analog of <c>Risk.PreTradeRiskContext</c>.
/// <see cref="Account"/>/<see cref="MarkPrice"/> are nullable by design: per the master prompt's
/// "missing, stale, conflicting or delayed data must fail closed" rule, each check that needs one
/// independently rejects the request when it is absent, rather than the engine refusing to run
/// at all. A pure data bundle assembled by the caller (<c>Application.Futures.
/// FuturesRiskEvaluationService</c>) — <c>TradingBot.Domain</c> has no project references, so
/// nothing here can itself reach out to fetch live data.
/// </summary>
public sealed record FuturesPreTradeRiskContext(
    FuturesOrderRequest Request,
    Instant EvaluatedAtUtc,
    SafetyState SafetyState,
    bool FuturesTradingPermitted,
    PositionMode CurrentPositionMode,
    FuturesRiskParameters Parameters,
    FuturesAccountSnapshot? Account = null,
    MarkPriceSample? MarkPrice = null);
