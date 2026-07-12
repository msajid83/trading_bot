using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies.DollarCostAveraging;

/// <summary>
/// A planned, schedule-driven accumulation strategy. <b>Disabled by default</b> — the very first
/// check in <see cref="Evaluate"/> is whether the caller has explicitly set <c>EnableDca</c> to
/// <c>true</c>. The schedule itself is entirely pre-committed and stateless: it buys a fixed
/// <c>EntryQuantity</c> every <c>IntervalBars</c> candles, derived purely from
/// <c>StrategyContext.Candles.Count</c>, up to a fixed <c>MaxPlannedEntries</c> lifetime cap. This
/// is deliberately <i>not</i> a reactive martingale ladder that adds size after a losing entry —
/// this strategy has no access to position, fill, or profit/loss data anywhere in
/// <see cref="StrategyContext"/>, so there is no information from which it even *could* compute an
/// escalating size; anti-martingale is structural here, not merely tested. Two safety checks still
/// apply per scheduled cycle: <see cref="MarketRegime.Abnormal"/> data skips that cycle outright
/// (a skipped cycle is not made up later — the schedule stays fixed), and when order-book data is
/// available, an excessively wide spread also skips the cycle.
/// </summary>
public sealed class DollarCostAveragingStrategy : IStrategy
{
    public static readonly IReadOnlyList<StrategyParameterDefinition> ParameterSchema =
    [
        StrategyParameterDefinition.Create("EnableDca", StrategyParameterType.Boolean, required: false, defaultValue: "false"),
        StrategyParameterDefinition.Create("IntervalBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "20", minValue: 1m, maxValue: 100000m),
        StrategyParameterDefinition.Create("MaxPlannedEntries", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 1m, maxValue: 1000m),
        StrategyParameterDefinition.Create("EntryQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
        StrategyParameterDefinition.Create("MaxSpreadBasisPoints", StrategyParameterType.Number, required: false, defaultValue: "20", minValue: 0m, maxValue: 10000m),
        StrategyParameterDefinition.Create("StopLossPercent", StrategyParameterType.Number, required: false, defaultValue: "8", minValue: 0.01m, maxValue: 100m),
        StrategyParameterDefinition.Create("TakeProfitPercent", StrategyParameterType.Number, required: false, defaultValue: "15", minValue: 0.01m, maxValue: 1000m),
    ];

    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "DollarCostAveraging",
        new Version(1, 0),
        "TradingBot Platform",
        "Planned dollar-cost-averaging strategy, disabled by default, with a fixed schedule and anti-martingale (never position-reactive) sizing.",
        ParameterSchema,
        StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        if (!StrategyParameterReader.GetBoolean(context.ParameterValues, Manifest.ParameterSchema, "EnableDca"))
        {
            return [];
        }

        DollarCostAveragingTradePlan? plan = BuildPlan(context);
        if (plan is null)
        {
            return [];
        }

        Quantity quantity = Quantity.Create(plan.Quantity);
        Price referencePrice = Price.Create(plan.EntryReferencePrice);
        Price stopLossPrice = Price.Create(plan.StopLossPrice);
        Price takeProfitPrice = Price.Create(plan.TakeProfitPrice);

        TradeIntent intent = TradeIntent.Create(
            Manifest.Name, context.Symbol, TradeSide.Buy, quantity, plan.Rationale, context.EvaluatedAtUtc,
            referencePrice, stopLossPrice, takeProfitPrice);

        return [intent];
    }

    private DollarCostAveragingTradePlan? BuildPlan(StrategyContext context)
    {
        if (context.Candles.Count == 0)
        {
            return null;
        }

        int intervalBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "IntervalBars");
        int candleCount = context.Candles.Count;
        if (candleCount % intervalBars != 0)
        {
            return null;
        }

        int entryNumber = candleCount / intervalBars;
        int maxPlannedEntries = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "MaxPlannedEntries");
        if (entryNumber > maxPlannedEntries)
        {
            return null;
        }

        if (context.Regime?.Regime == MarketRegime.Abnormal)
        {
            return null;
        }

        OrderBookLevel? bestBid = context.Bids is { Count: > 0 } bids ? bids[0] : null;
        OrderBookLevel? bestAsk = context.Asks is { Count: > 0 } asks ? asks[0] : null;
        BidAskSpread? spread = SpreadCalculator.Calculate(bestBid, bestAsk);
        if (spread is not null)
        {
            decimal maxSpreadBasisPoints = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MaxSpreadBasisPoints");
            if (spread.SpreadBasisPoints > maxSpreadBasisPoints)
            {
                return null;
            }
        }

        decimal entryQuantity = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "EntryQuantity");
        decimal entry = context.Candles[^1].Close;

        decimal stopLossPercent = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "StopLossPercent");
        decimal takeProfitPercent = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "TakeProfitPercent");
        decimal stop = entry * (1m - (stopLossPercent / 100m));
        decimal target = entry * (1m + (takeProfitPercent / 100m));

        string rationale =
            $"Planned DCA entry {entryNumber} of {maxPlannedEntries} (every {intervalBars} bars), fixed quantity {entryQuantity} " +
            $"(anti-martingale: size never increases with entry count). Entry price {entry}, fixed stop {stop} (-{stopLossPercent}%), " +
            $"fixed target {target} (+{takeProfitPercent}%).";

        return new DollarCostAveragingTradePlan(entry, entryQuantity, entryNumber, maxPlannedEntries, stop, target, rationale);
    }
}
