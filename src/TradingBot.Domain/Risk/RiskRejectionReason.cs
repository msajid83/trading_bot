namespace TradingBot.Domain.Risk;

/// <summary>
/// Categorized reasons a risk decision was not a clean approval. Kept as a coarse, extensible
/// category set here; the full risk rule catalog is implemented in stage 22 (Pre-Trade Risk
/// Engine), which is also where <see cref="InvalidOrderParameters"/> through
/// <see cref="DataUnavailable"/> were added — one per named check category the engine evaluates
/// that didn't already have a matching reason from stage 2. The UI/UX standard requires showing
/// rejected-trade reasons to the operator, so this must be a stable, user-facing vocabulary rather
/// than an internal error code.
/// </summary>
public enum RiskRejectionReason
{
    InsufficientBalance,
    ExceedsPositionLimit,
    ExceedsDrawdownLimit,
    StaleMarketData,
    DisallowedInstrument,
    TradingHalted,
    Other,

    /// <summary>Order price or quantity violates an exchange <c>PRICE_FILTER</c>/<c>LOT_SIZE</c>
    /// filter, or the symbol's trading status is not tradable.</summary>
    InvalidOrderParameters,

    /// <summary>Order notional violates the exchange's notional filter or a configured ceiling.</summary>
    ExceedsNotionalLimit,

    /// <summary>Bid/ask spread exceeds the configured maximum.</summary>
    ExcessiveSpread,

    /// <summary>Estimated market-order slippage exceeds the configured maximum, or the book
    /// cannot absorb the requested quantity.</summary>
    ExcessiveSlippage,

    /// <summary>Reward-to-risk ratio, computed from the intent's stop/target against its
    /// reference price, is below the configured minimum.</summary>
    InsufficientRewardToRisk,

    /// <summary>Expected net edge (reward net of estimated round-trip cost) is not positive.</summary>
    NegativeExpectedEdge,

    /// <summary>An open position or another pending intent already exists for this symbol and
    /// side.</summary>
    DuplicateTrade,

    /// <summary>The current time falls outside the configured trading schedule.</summary>
    OutsideTradingSchedule,

    /// <summary>Market regime/volatility is too extreme to trade safely.</summary>
    ExcessiveVolatility,

    /// <summary>A check's required input (account snapshot, symbol info, order book, candles,
    /// regime classification) was not supplied. Per the master prompt's "missing, stale,
    /// conflicting or delayed data must fail closed" rule, this is a rejection, not a skipped
    /// check.</summary>
    DataUnavailable,
}
