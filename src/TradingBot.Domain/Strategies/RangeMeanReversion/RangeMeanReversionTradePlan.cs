using TradingBot.Domain.Trading;

namespace TradingBot.Domain.Strategies.RangeMeanReversion;

/// <summary>
/// The lifecycle plan behind one <c>RangeMeanReversionStrategy</c> proposal: a bounce off
/// <see cref="SupportPrice"/> (a buy) or a fade off <see cref="ResistancePrice"/> (a sell), with a
/// stop just outside the range boundary and a target somewhere across the range toward the
/// opposite boundary. <see cref="ExpectedNetEdge"/>/<see cref="RewardToRiskRatio"/> are reward net
/// of an assumed round-trip cost relative to risk, checked against a configurable minimum before
/// any <c>TradeIntent</c> is proposed.
/// </summary>
public sealed record RangeMeanReversionTradePlan(
    TradeSide Side,
    decimal EntryReferencePrice,
    decimal SupportPrice,
    decimal ResistancePrice,
    decimal StopLossPrice,
    decimal TakeProfitPrice,
    decimal EstimatedRoundTripCost,
    decimal ExpectedNetEdge,
    decimal RewardToRiskRatio,
    string Rationale);
