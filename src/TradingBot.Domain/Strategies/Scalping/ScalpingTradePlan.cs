using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Strategies.Scalping;

/// <summary>The lifecycle plan behind one <c>ScalpingStrategy</c> proposal: a tight, ATR-bounded
/// stop and target, and the net edge computed from the *actual* measured spread
/// (<see cref="SpreadBasisPoints"/>) rather than an assumed cost — the more accurate estimate
/// order-book access makes possible.</summary>
public sealed record ScalpingTradePlan(
    TradeSide Side,
    decimal EntryReferencePrice,
    decimal StopLossPrice,
    decimal TakeProfitPrice,
    decimal SpreadBasisPoints,
    decimal ExpectedNetEdge,
    decimal RewardToRiskRatio,
    string Rationale);
