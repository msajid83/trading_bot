namespace TradingBot.Domain.Risk;

/// <summary>
/// Categorized reasons a risk decision was not a clean approval. Kept as a coarse, extensible
/// category set here; the full risk rule catalog is implemented in stage 22 (Pre-Trade Risk
/// Engine). The UI/UX standard requires showing rejected-trade reasons to the operator, so this
/// must be a stable, user-facing vocabulary rather than an internal error code.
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
}
