using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies.Scalping;

/// <summary>
/// A bounded, very-short-horizon mean-reversion scalper. <b>Disabled by default</b> — the very
/// first check in <see cref="Evaluate"/> is whether the caller has explicitly set
/// <c>EnableScalping</c> to <c>true</c> in <see cref="StrategyContext.ParameterValues"/>; every
/// other check below only runs once that gate has already passed. Every remaining check must also
/// pass:
/// <list type="number">
/// <item><b>Latency</b> — the most recent candle must be within <c>MaxDataAgeSeconds</c> of
/// <see cref="StrategyContext.EvaluatedAtUtc"/>. Scalping on stale data is not bounded risk, it's
/// blind risk.</item>
/// <item><b>Data quality</b> — <see cref="MarketRegime.Abnormal"/> vetoes the trade outright.</item>
/// <item><b>Cost</b> — the *actual* measured spread (<see cref="SpreadCalculator"/>, using
/// <see cref="StrategyContext.Bids"/>/<see cref="StrategyContext.Asks"/>) must be at or below
/// <c>MaxSpreadBasisPoints</c>. No order-book data at all fails closed — scalping without knowing
/// the real spread is exactly the mistake this stage exists to prevent.</item>
/// <item><b>Liquidity</b> — combined top-of-book size must be at least <c>MinimumTopOfBookVolume</c>.</item>
/// <item><b>Entry trigger</b> — a short-period <see cref="RelativeStrengthIndex"/> extreme.</item>
/// <item><b>Expected net edge</b> — reward net of the *actual* spread cost (not an assumed one)
/// against a tight ATR-based stop, gated by a configurable minimum reward-to-risk ratio.</item>
/// </list>
/// Position size is additionally capped at <c>MaxPositionQuantity</c> regardless of
/// <c>RequestedQuantity</c> — the "bounded" half of "bounded scalping."
/// </summary>
public sealed class ScalpingStrategy : IStrategy
{
    public static readonly IReadOnlyList<StrategyParameterDefinition> ParameterSchema =
    [
        StrategyParameterDefinition.Create("EnableScalping", StrategyParameterType.Boolean, required: false, defaultValue: "false"),
        StrategyParameterDefinition.Create("MaxDataAgeSeconds", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 1m, maxValue: 3600m),
        StrategyParameterDefinition.Create("MaxSpreadBasisPoints", StrategyParameterType.Number, required: false, defaultValue: "3", minValue: 0m, maxValue: 1000m),
        StrategyParameterDefinition.Create("MinimumTopOfBookVolume", StrategyParameterType.Number, required: false, defaultValue: "0.001", minValue: 0m, maxValue: 1000000000m),
        StrategyParameterDefinition.Create("RsiPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("OversoldRsiThreshold", StrategyParameterType.Number, required: false, defaultValue: "20", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("OverboughtRsiThreshold", StrategyParameterType.Number, required: false, defaultValue: "80", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("AtrPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("StopAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "0.5", minValue: 0.01m, maxValue: 5m),
        StrategyParameterDefinition.Create("TargetAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "1.0", minValue: 0.01m, maxValue: 10m),
        StrategyParameterDefinition.Create("MinimumRewardToRiskRatio", StrategyParameterType.Number, required: false, defaultValue: "1.2", minValue: 0m, maxValue: 50m),
        StrategyParameterDefinition.Create("MaxPositionQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
        StrategyParameterDefinition.Create("RequestedQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
    ];

    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "Scalping",
        new Version(1, 0),
        "TradingBot Platform",
        "Bounded scalping strategy, disabled by default, with strict cost/liquidity/latency constraints.",
        ParameterSchema,
        StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        if (!StrategyParameterReader.GetBoolean(context.ParameterValues, Manifest.ParameterSchema, "EnableScalping"))
        {
            return [];
        }

        ScalpingTradePlan? plan = BuildPlan(context);
        if (plan is null)
        {
            return [];
        }

        decimal requestedQuantity = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "RequestedQuantity");
        decimal maxPositionQuantity = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MaxPositionQuantity");
        Quantity quantity = Quantity.Create(Math.Min(requestedQuantity, maxPositionQuantity));
        Price referencePrice = Price.Create(plan.EntryReferencePrice);
        Price stopLossPrice = Price.Create(plan.StopLossPrice);
        Price takeProfitPrice = Price.Create(plan.TakeProfitPrice);

        TradeIntent intent = TradeIntent.Create(
            Manifest.Name, context.Symbol, plan.Side, quantity, plan.Rationale, context.EvaluatedAtUtc,
            referencePrice, stopLossPrice, takeProfitPrice);

        return [intent];
    }

    private ScalpingTradePlan? BuildPlan(StrategyContext context)
    {
        if (context.Candles.Count == 0)
        {
            return null;
        }

        Candle lastCandle = context.Candles[^1];

        int maxDataAgeSeconds = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "MaxDataAgeSeconds");
        TimeSpan age = context.EvaluatedAtUtc.Value - lastCandle.CloseTimeUtc.Value;
        if (age < TimeSpan.Zero || age > TimeSpan.FromSeconds(maxDataAgeSeconds))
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
        if (spread is null)
        {
            return null;
        }

        decimal maxSpreadBasisPoints = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MaxSpreadBasisPoints");
        if (spread.SpreadBasisPoints > maxSpreadBasisPoints)
        {
            return null;
        }

        decimal minimumTopOfBookVolume = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumTopOfBookVolume");
        decimal topOfBookVolume = bestBid!.Value.Quantity + bestAsk!.Value.Quantity;
        if (topOfBookVolume < minimumTopOfBookVolume)
        {
            return null;
        }

        int rsiPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "RsiPeriod");
        IReadOnlyList<IndicatorPoint> rsi = RelativeStrengthIndex.Calculate(context.Candles, rsiPeriod);
        if (rsi.Count == 0 || rsi[^1].Timestamp.Value != lastCandle.CloseTimeUtc.Value)
        {
            return null;
        }

        decimal rsiValue = rsi[^1].Value;
        decimal oversoldThreshold = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "OversoldRsiThreshold");
        decimal overboughtThreshold = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "OverboughtRsiThreshold");

        TradeSide? side = rsiValue <= oversoldThreshold ? TradeSide.Buy
            : rsiValue >= overboughtThreshold ? TradeSide.Sell
            : null;
        if (side is null)
        {
            return null;
        }

        int atrPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "AtrPeriod");
        IReadOnlyList<IndicatorPoint> atr = AverageTrueRange.Calculate(context.Candles, atrPeriod);
        if (atr.Count == 0 || atr[^1].Timestamp.Value != lastCandle.CloseTimeUtc.Value)
        {
            return null;
        }

        decimal atrValue = atr[^1].Value;
        if (atrValue <= 0m)
        {
            return null;
        }

        decimal entry = lastCandle.Close;
        decimal stopMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "StopAtrMultiplier");
        decimal targetMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "TargetAtrMultiplier");

        decimal stop = side == TradeSide.Buy ? entry - (stopMultiplier * atrValue) : entry + (stopMultiplier * atrValue);
        decimal target = side == TradeSide.Buy ? entry + (targetMultiplier * atrValue) : entry - (targetMultiplier * atrValue);

        if (stop <= 0m)
        {
            return null;
        }

        decimal riskDistance = Math.Abs(entry - stop);
        decimal rewardDistance = Math.Abs(target - entry);
        if (riskDistance <= 0m)
        {
            return null;
        }

        decimal estimatedCost = entry * (spread.SpreadBasisPoints / 10000m);
        decimal netEdge = rewardDistance - estimatedCost;
        decimal rewardToRisk = netEdge / riskDistance;

        decimal minimumRewardToRisk = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumRewardToRiskRatio");
        if (rewardToRisk < minimumRewardToRisk)
        {
            return null;
        }

        string rationale =
            $"Scalping {side}: RSI {rsiValue:0.#} {(side == TradeSide.Buy ? "oversold" : "overbought")}, actual spread {spread.SpreadBasisPoints:0.##}bps " +
            $"within the {maxSpreadBasisPoints}bps limit. Entry {entry}, stop {stop}, target {target}, expected net edge {netEdge:0.####} " +
            $"({rewardToRisk:0.##}R after actual spread cost).";

        return new ScalpingTradePlan(side.Value, entry, stop, target, spread.SpreadBasisPoints, netEdge, rewardToRisk, rationale);
    }
}
