namespace TradingBot.Domain.Strategies.DollarCostAveraging;

/// <summary>
/// One scheduled rung of a planned dollar-cost-averaging ladder. <see cref="Quantity"/> is always
/// the plan's fixed <c>EntryQuantity</c> parameter, never a value computed from prior fills or
/// losses — <c>DollarCostAveragingStrategy</c> has no access to position or profit/loss data in
/// the first place, so there is no code path through which size could scale up in response to
/// losing rungs. That absence is the anti-martingale guarantee, not a check to remember to run.
/// </summary>
public sealed record DollarCostAveragingTradePlan(
    decimal EntryReferencePrice,
    decimal Quantity,
    int EntryNumber,
    int MaxPlannedEntries,
    decimal StopLossPrice,
    decimal TakeProfitPrice,
    string Rationale);
