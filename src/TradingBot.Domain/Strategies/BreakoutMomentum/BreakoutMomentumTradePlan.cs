using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Strategies.BreakoutMomentum;

/// <summary>The lifecycle plan behind one <c>BreakoutMomentumStrategy</c> proposal: an ATR-based
/// stop and target around the entry, and the quantitative case for taking the trade
/// (<see cref="ExpectedNetEdge"/>/<see cref="RewardToRiskRatio"/> — reward net of an assumed
/// round-trip cost, relative to risk).</summary>
public sealed record BreakoutMomentumTradePlan(
    BreakoutMomentumSetupType SetupType,
    TradeSide Side,
    decimal EntryReferencePrice,
    decimal StopLossPrice,
    decimal TakeProfitPrice,
    decimal EstimatedRoundTripCost,
    decimal ExpectedNetEdge,
    decimal RewardToRiskRatio,
    string Rationale);
