using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Strategies.TrendFollowing;

/// <summary>
/// The lifecycle plan behind one <c>TrendFollowingStrategy</c> proposal: how the trade would be
/// entered, where it would be invalidated (<see cref="StopLossPrice"/>), where it would be taken
/// off (<see cref="TakeProfitPrice"/>), and the quantitative case for taking it at all
/// (<see cref="ExpectedNetEdge"/>, <see cref="RewardToRiskRatio"/> — reward net of estimated
/// round-trip cost, relative to risk). This is computed and checked against
/// <c>MinimumRewardToRiskRatio</c> before a <c>TradeIntent</c> is ever proposed; a setup that
/// doesn't clear the bar produces no plan and no intent.
/// </summary>
public sealed record TrendFollowingTradePlan(
    TrendFollowingSetupType SetupType,
    TradeSide Side,
    decimal EntryReferencePrice,
    decimal StopLossPrice,
    decimal TakeProfitPrice,
    decimal EstimatedRoundTripCost,
    decimal ExpectedNetEdge,
    decimal RewardToRiskRatio,
    string Rationale);
