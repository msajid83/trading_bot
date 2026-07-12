using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies.RangeMeanReversion;

/// <summary>
/// A range mean-reversion strategy proposing at most one <see cref="TradeIntent"/> per evaluation,
/// gated by checks that all must pass:
/// <list type="number">
/// <item><b>Regime eligibility</b> — <see cref="StrategyContext.Regime"/> must be
/// <see cref="MarketRegime.Ranging"/> with confidence at or above <c>MinimumRegimeConfidence</c>.
/// Any other regime, including <see cref="MarketRegime.Trending"/>, produces no trade.</item>
/// <item><b>Trending-market safeguard</b> — a confirmed <see cref="BreakOfStructureDetector"/>
/// break in either direction within the last <c>StructureBreakSafeguardLookbackBars</c> bars is
/// treated as evidence the range may already be failing, even if the (hysteresis-lagged) regime
/// classifier still reports Ranging — this alone vetoes the trade.</item>
/// <item><b>Range validation</b> — <see cref="SwingPointDetector"/>/<see cref="SupportResistanceDetector"/>
/// must find at least one support and one resistance level, the range must be at least
/// <c>MinimumRangeWidthAtrMultiple</c> ATRs wide (volatility context: a "range" narrower than its
/// own noise isn't tradeable), and the current close must sit inside it.</item>
/// <item><b>Oscillator confirmation</b> — price must be within <c>ProximityAtrMultiplier</c> ATRs
/// of a boundary, with <see cref="RelativeStrengthIndex"/> confirming: oversold near support (buy)
/// or overbought near resistance (sell).</item>
/// <item><b>Expected net edge</b> — the reward to the opposite boundary (scaled by
/// <c>TargetRangeFraction</c>), net of an assumed round-trip cost, must clear
/// <c>MinimumRewardToRiskRatio</c> against the ATR-based stop distance.</item>
/// </list>
/// </summary>
public sealed class RangeMeanReversionStrategy : IStrategy
{
    public static readonly IReadOnlyList<StrategyParameterDefinition> ParameterSchema =
    [
        StrategyParameterDefinition.Create("RsiPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("AtrPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("OversoldRsiThreshold", StrategyParameterType.Number, required: false, defaultValue: "30", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("OverboughtRsiThreshold", StrategyParameterType.Number, required: false, defaultValue: "70", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("SwingLookback", StrategyParameterType.WholeNumber, required: false, defaultValue: "2", minValue: 1m, maxValue: 50m),
        StrategyParameterDefinition.Create("SupportResistanceTolerancePercent", StrategyParameterType.Number, required: false, defaultValue: "0.5", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("ProximityAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "0.5", minValue: 0m, maxValue: 10m),
        StrategyParameterDefinition.Create("StopAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "0.5", minValue: 0.01m, maxValue: 10m),
        StrategyParameterDefinition.Create("TargetRangeFraction", StrategyParameterType.Number, required: false, defaultValue: "1.0", minValue: 0.01m, maxValue: 1m),
        StrategyParameterDefinition.Create("MinimumRangeWidthAtrMultiple", StrategyParameterType.Number, required: false, defaultValue: "2.0", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("MinimumRewardToRiskRatio", StrategyParameterType.Number, required: false, defaultValue: "1.2", minValue: 0m, maxValue: 50m),
        StrategyParameterDefinition.Create("EstimatedRoundTripCostBasisPoints", StrategyParameterType.Number, required: false, defaultValue: "10", minValue: 0m, maxValue: 1000m),
        StrategyParameterDefinition.Create("StructureBreakSafeguardLookbackBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "10", minValue: 0m, maxValue: 500m),
        StrategyParameterDefinition.Create("MinimumRegimeConfidence", StrategyParameterType.Number, required: false, defaultValue: "0.3", minValue: 0m, maxValue: 1m),
        StrategyParameterDefinition.Create("RequestedQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
    ];

    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "RangeMeanReversion",
        new Version(1, 0),
        "TradingBot Platform",
        "Range mean-reversion strategy with range validation, oscillator confirmation, volatility context, and trending-market safeguards.",
        ParameterSchema,
        StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        RangeMeanReversionTradePlan? plan = BuildPlan(context);
        if (plan is null)
        {
            return [];
        }

        Quantity quantity = Quantity.Create(StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "RequestedQuantity"));
        Price referencePrice = Price.Create(plan.EntryReferencePrice);
        Price stopLossPrice = Price.Create(plan.StopLossPrice);
        Price takeProfitPrice = Price.Create(plan.TakeProfitPrice);

        TradeIntent intent = TradeIntent.Create(
            Manifest.Name, context.Symbol, plan.Side, quantity, plan.Rationale, context.EvaluatedAtUtc,
            referencePrice, stopLossPrice, takeProfitPrice);

        return [intent];
    }

    private RangeMeanReversionTradePlan? BuildPlan(StrategyContext context)
    {
        if (context.Regime is not { } regime || regime.Regime != MarketRegime.Ranging)
        {
            return null;
        }

        decimal minimumConfidence = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumRegimeConfidence");
        if (regime.Confidence.Value < minimumConfidence)
        {
            return null;
        }

        if (context.Candles.Count == 0)
        {
            return null;
        }

        int swingLookback = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "SwingLookback");
        int safeguardLookbackBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "StructureBreakSafeguardLookbackBars");
        if (HasRecentStructureBreak(context.Candles, swingLookback, safeguardLookbackBars))
        {
            return null;
        }

        decimal tolerancePercent = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "SupportResistanceTolerancePercent");
        IReadOnlyList<SwingPoint> swings = SwingPointDetector.Detect(context.Candles, swingLookback);
        IReadOnlyList<SupportResistanceLevel> levels = SupportResistanceDetector.Detect(swings, tolerancePercent);

        SupportResistanceLevel? support = levels
            .Where(l => l.Kind == SupportResistanceKind.Support)
            .OrderByDescending(l => l.TouchCount)
            .FirstOrDefault();
        SupportResistanceLevel? resistance = levels
            .Where(l => l.Kind == SupportResistanceKind.Resistance)
            .OrderByDescending(l => l.TouchCount)
            .FirstOrDefault();

        if (support is null || resistance is null || resistance.Price <= support.Price)
        {
            return null;
        }

        int atrPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "AtrPeriod");
        IReadOnlyList<IndicatorPoint> atr = AverageTrueRange.Calculate(context.Candles, atrPeriod);
        Candle lastCandle = context.Candles[^1];
        if (atr.Count == 0 || atr[^1].Timestamp.Value != lastCandle.CloseTimeUtc.Value)
        {
            return null;
        }

        decimal atrValue = atr[^1].Value;
        decimal rangeWidth = resistance.Price - support.Price;
        decimal minimumRangeWidthAtrMultiple = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumRangeWidthAtrMultiple");
        if (atrValue <= 0m || rangeWidth < minimumRangeWidthAtrMultiple * atrValue)
        {
            return null;
        }

        decimal currentPrice = lastCandle.Close;
        if (currentPrice < support.Price || currentPrice > resistance.Price)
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
        decimal proximityAtrMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "ProximityAtrMultiplier");
        decimal oversoldThreshold = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "OversoldRsiThreshold");
        decimal overboughtThreshold = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "OverboughtRsiThreshold");

        bool nearSupport = currentPrice - support.Price <= proximityAtrMultiplier * atrValue;
        bool nearResistance = resistance.Price - currentPrice <= proximityAtrMultiplier * atrValue;

        TradeSide? side = nearSupport && rsiValue <= oversoldThreshold ? TradeSide.Buy
            : nearResistance && rsiValue >= overboughtThreshold ? TradeSide.Sell
            : null;

        if (side is null)
        {
            return null;
        }

        return TryBuildPlanForConfirmedSetup(context, side.Value, regime, currentPrice, support.Price, resistance.Price, atrValue, rsiValue);
    }

    private RangeMeanReversionTradePlan? TryBuildPlanForConfirmedSetup(
        StrategyContext context, TradeSide side, MarketRegimeClassification regime,
        decimal entry, decimal supportPrice, decimal resistancePrice, decimal atrValue, decimal rsiValue)
    {
        decimal stopAtrMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "StopAtrMultiplier");
        decimal targetRangeFraction = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "TargetRangeFraction");
        decimal rangeWidth = resistancePrice - supportPrice;

        decimal stop, target;
        if (side == TradeSide.Buy)
        {
            stop = supportPrice - (stopAtrMultiplier * atrValue);
            target = supportPrice + (rangeWidth * targetRangeFraction);
        }
        else
        {
            stop = resistancePrice + (stopAtrMultiplier * atrValue);
            target = resistancePrice - (rangeWidth * targetRangeFraction);
        }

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

        decimal costBasisPoints = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "EstimatedRoundTripCostBasisPoints");
        decimal estimatedCost = entry * (costBasisPoints / 10000m);
        decimal netEdge = rewardDistance - estimatedCost;
        decimal rewardToRisk = netEdge / riskDistance;

        decimal minimumRewardToRisk = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumRewardToRiskRatio");
        if (rewardToRisk < minimumRewardToRisk)
        {
            return null;
        }

        string boundaryDescription = side == TradeSide.Buy ? "oversold near support" : "overbought near resistance";
        string rationale =
            $"Range mean reversion {side} in a {regime.Regime} regime (confidence {regime.Confidence.Value:P0}), RSI {rsiValue:0.#} " +
            $"{boundaryDescription} {supportPrice}/{resistancePrice}. Entry {entry}, stop {stop}, target {target}, " +
            $"expected net edge {netEdge:0.####} ({rewardToRisk:0.##}R after an estimated {costBasisPoints}bps round-trip cost).";

        return new RangeMeanReversionTradePlan(side, entry, supportPrice, resistancePrice, stop, target, estimatedCost, netEdge, rewardToRisk, rationale);
    }

    private static bool HasRecentStructureBreak(IReadOnlyList<Candle> candles, int swingLookback, int safeguardLookbackBars)
    {
        IReadOnlyList<StructureBreak> breaks = BreakOfStructureDetector.Detect(candles, swingLookback);
        if (breaks.Count == 0)
        {
            return false;
        }

        StructureBreak lastBreak = breaks[^1];
        int breakIndex = -1;
        for (int i = candles.Count - 1; i >= 0; i--)
        {
            if (candles[i].CloseTimeUtc.Value == lastBreak.Timestamp.Value)
            {
                breakIndex = i;
                break;
            }
        }

        if (breakIndex < 0)
        {
            return false;
        }

        int barsSinceBreak = candles.Count - 1 - breakIndex;
        return barsSinceBreak <= safeguardLookbackBars;
    }
}
