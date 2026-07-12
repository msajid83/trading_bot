using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies.TrendFollowing;

/// <summary>
/// A trend-following strategy proposing at most one <see cref="TradeIntent"/> per evaluation,
/// gated by four independent checks, all of which must pass:
/// <list type="number">
/// <item><b>Regime eligibility</b> — <see cref="StrategyContext.Regime"/> must be
/// <see cref="MarketRegime.Trending"/> with a clear (non-neutral) direction and confidence at or
/// above <c>MinimumRegimeConfidence</c>.</item>
/// <item><b>Multi-timeframe confirmation</b> — <see cref="StrategyContext.HigherTimeframeCandles"/>
/// must show the same direction (a simple close-vs-close-N-bars-ago read) as the current-timeframe
/// regime; missing higher-timeframe data means no trade, not a skipped check.</item>
/// <item><b>Entry trigger</b> — either a <see cref="TrendFollowingSetupType.Pullback"/> (the latest
/// bar touched the EMA and closed back in the trend direction) or a
/// <see cref="TrendFollowingSetupType.Continuation"/> (a confirmed <see cref="BreakOfStructureDetector"/>
/// break, in the trend direction, within the last few bars).</item>
/// <item><b>Expected net edge</b> — an ATR-based stop/target's reward, net of an assumed
/// round-trip cost (<c>EstimatedRoundTripCostBasisPoints</c>), must clear
/// <c>MinimumRewardToRiskRatio</c> against the ATR-based risk distance.</item>
/// </list>
/// Any failed check produces an empty result — no partial or speculative proposal.
/// </summary>
public sealed class TrendFollowingStrategy : IStrategy
{
    public static readonly IReadOnlyList<StrategyParameterDefinition> ParameterSchema =
    [
        StrategyParameterDefinition.Create("EmaPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "21", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("AtrPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("StopAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "1.5", minValue: 0.1m, maxValue: 10m),
        StrategyParameterDefinition.Create("TargetAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "3", minValue: 0.1m, maxValue: 20m),
        StrategyParameterDefinition.Create("MinimumRewardToRiskRatio", StrategyParameterType.Number, required: false, defaultValue: "1.5", minValue: 0m, maxValue: 50m),
        StrategyParameterDefinition.Create("EstimatedRoundTripCostBasisPoints", StrategyParameterType.Number, required: false, defaultValue: "10", minValue: 0m, maxValue: 1000m),
        StrategyParameterDefinition.Create("HigherTimeframeLookback", StrategyParameterType.WholeNumber, required: false, defaultValue: "20", minValue: 1m, maxValue: 500m),
        StrategyParameterDefinition.Create("SwingLookback", StrategyParameterType.WholeNumber, required: false, defaultValue: "2", minValue: 1m, maxValue: 50m),
        StrategyParameterDefinition.Create("ContinuationRecencyBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 1m, maxValue: 100m),
        StrategyParameterDefinition.Create("MinimumRegimeConfidence", StrategyParameterType.Number, required: false, defaultValue: "0.3", minValue: 0m, maxValue: 1m),
        StrategyParameterDefinition.Create("RequestedQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
    ];

    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "TrendFollowing",
        new Version(1, 0),
        "TradingBot Platform",
        "Trend pullback and continuation strategy with regime eligibility, multi-timeframe confirmation, and expected-net-edge gating.",
        ParameterSchema,
        StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        TrendFollowingTradePlan? plan = BuildPlan(context);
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

    private TrendFollowingTradePlan? BuildPlan(StrategyContext context)
    {
        if (context.Regime is not { } regime || regime.Regime != MarketRegime.Trending)
        {
            return null;
        }

        decimal minimumConfidence = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumRegimeConfidence");
        if (regime.Confidence.Value < minimumConfidence)
        {
            return null;
        }

        if (regime.TrendDirection is not (SignalDirection.Bullish or SignalDirection.Bearish))
        {
            return null;
        }

        bool isBullish = regime.TrendDirection == SignalDirection.Bullish;

        int higherTimeframeLookback = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "HigherTimeframeLookback");
        SignalDirection? higherTimeframeDirection = DetermineHigherTimeframeDirection(context.HigherTimeframeCandles, higherTimeframeLookback);
        if (higherTimeframeDirection != regime.TrendDirection)
        {
            return null;
        }

        if (context.Candles.Count == 0)
        {
            return null;
        }

        int emaPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "EmaPeriod");
        int atrPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "AtrPeriod");
        IReadOnlyList<IndicatorPoint> ema = ExponentialMovingAverage.Calculate(context.Candles, emaPeriod);
        IReadOnlyList<IndicatorPoint> atr = AverageTrueRange.Calculate(context.Candles, atrPeriod);

        Candle lastCandle = context.Candles[^1];
        if (ema.Count == 0 || atr.Count == 0 || ema[^1].Timestamp.Value != lastCandle.CloseTimeUtc.Value || atr[^1].Timestamp.Value != lastCandle.CloseTimeUtc.Value)
        {
            return null;
        }

        int swingLookback = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "SwingLookback");
        int continuationRecencyBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "ContinuationRecencyBars");

        TrendFollowingSetupType? setupType = IsPullbackResumption(lastCandle, ema[^1].Value, isBullish)
            ? TrendFollowingSetupType.Pullback
            : HasRecentContinuationBreak(context.Candles, isBullish, swingLookback, continuationRecencyBars)
                ? TrendFollowingSetupType.Continuation
                : null;

        if (setupType is null)
        {
            return null;
        }

        return TryBuildPlanForConfirmedSetup(context, setupType.Value, regime, lastCandle, atr[^1].Value, isBullish);
    }

    private TrendFollowingTradePlan? TryBuildPlanForConfirmedSetup(
        StrategyContext context, TrendFollowingSetupType setupType, MarketRegimeClassification regime, Candle lastCandle, decimal atrValue, bool isBullish)
    {
        decimal stopMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "StopAtrMultiplier");
        decimal targetMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "TargetAtrMultiplier");

        decimal entry = lastCandle.Close;
        decimal stop = isBullish ? entry - (stopMultiplier * atrValue) : entry + (stopMultiplier * atrValue);
        decimal target = isBullish ? entry + (targetMultiplier * atrValue) : entry - (targetMultiplier * atrValue);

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

        TradeSide side = isBullish ? TradeSide.Buy : TradeSide.Sell;
        string rationale =
            $"{setupType} setup in a {regime.Regime} regime ({regime.TrendDirection}, confidence {regime.Confidence.Value:P0}), " +
            $"confirmed by higher-timeframe direction. Entry {entry}, stop {stop}, target {target}, " +
            $"expected net edge {netEdge:0.####} ({rewardToRisk:0.##}R after an estimated {costBasisPoints}bps round-trip cost).";

        return new TrendFollowingTradePlan(setupType, side, entry, stop, target, estimatedCost, netEdge, rewardToRisk, rationale);
    }

    private static SignalDirection? DetermineHigherTimeframeDirection(IReadOnlyList<Candle>? higherTimeframeCandles, int lookback)
    {
        if (higherTimeframeCandles is null || higherTimeframeCandles.Count <= lookback)
        {
            return null;
        }

        decimal recent = higherTimeframeCandles[^1].Close;
        decimal past = higherTimeframeCandles[^(1 + lookback)].Close;

        if (recent > past)
        {
            return SignalDirection.Bullish;
        }

        if (recent < past)
        {
            return SignalDirection.Bearish;
        }

        return SignalDirection.Neutral;
    }

    private static bool IsPullbackResumption(Candle lastCandle, decimal emaValue, bool isBullish) =>
        isBullish
            ? lastCandle.Low <= emaValue && lastCandle.Close > emaValue
            : lastCandle.High >= emaValue && lastCandle.Close < emaValue;

    private static bool HasRecentContinuationBreak(IReadOnlyList<Candle> candles, bool isBullish, int swingLookback, int recencyBars)
    {
        IReadOnlyList<StructureBreak> breaks = BreakOfStructureDetector.Detect(candles, swingLookback);
        if (breaks.Count == 0)
        {
            return false;
        }

        StructureBreak lastBreak = breaks[^1];
        BreakOfStructureDirection expectedDirection = isBullish ? BreakOfStructureDirection.Bullish : BreakOfStructureDirection.Bearish;
        if (lastBreak.Direction != expectedDirection)
        {
            return false;
        }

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
        return barsSinceBreak <= recencyBars;
    }
}
