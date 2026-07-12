using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies.BreakoutMomentum;

/// <summary>
/// A breakout/retest/momentum strategy proposing at most one <see cref="TradeIntent"/> per
/// evaluation. Every check below must pass before any entry trigger is even considered:
/// <list type="number">
/// <item><b>Regime eligibility</b> — <see cref="MarketRegime.Breakout"/> or
/// <see cref="MarketRegime.Trending"/>, a clear direction, minimum confidence.</item>
/// <item><b>Compression</b> — the <see cref="DonchianChannel"/> width, measured over a window
/// *before* the most recent <c>CompressionLookbackBars</c> bars, must be at or below
/// <c>MaxCompressionAtrMultiple</c> ATRs — evidence the move started from a genuine squeeze, not
/// from already-elevated volatility.</item>
/// <item><b>Volume</b> — the latest bar's volume must be at least <c>MinimumVolumeMultiple</c>
/// times the average of the preceding <c>VolumeLookbackBars</c> bars.</item>
/// <item><b>Relative strength</b> — <see cref="RelativeStrengthIndex"/> must confirm direction
/// (RSI's own name is literally "Relative Strength Index").</item>
/// </list>
/// Only once all four pass does the strategy look for an entry trigger, tried in priority order:
/// <b>Retest</b> (a confirmed compression-boundary breakout that has since pulled back to the
/// level and resumed — the false-breakout control and setup expiry both apply here via
/// <see cref="BreakoutDetector"/>, see <see cref="TryFindQualifyingBreakout"/>), <b>Breakout</b>
/// (the same confirmed breakout, still extending with no retest yet), or <b>Momentum</b> (no fresh
/// qualifying breakout, but strong recent rate-of-change in the trend direction). Finally, expected
/// net edge (ATR-based reward net of an assumed cost, against ATR-based risk) must clear a
/// configurable minimum reward-to-risk ratio.
/// </summary>
public sealed class BreakoutMomentumStrategy : IStrategy
{
    public static readonly IReadOnlyList<StrategyParameterDefinition> ParameterSchema =
    [
        StrategyParameterDefinition.Create("AtrPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("RsiPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("MinimumBullishRsi", StrategyParameterType.Number, required: false, defaultValue: "55", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("MaximumBearishRsi", StrategyParameterType.Number, required: false, defaultValue: "45", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("VolumeLookbackBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "20", minValue: 1m, maxValue: 500m),
        StrategyParameterDefinition.Create("MinimumVolumeMultiple", StrategyParameterType.Number, required: false, defaultValue: "1.5", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("CompressionPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "10", minValue: 2m, maxValue: 500m),
        StrategyParameterDefinition.Create("CompressionLookbackBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 1m, maxValue: 500m),
        StrategyParameterDefinition.Create("MaxCompressionAtrMultiple", StrategyParameterType.Number, required: false, defaultValue: "3.0", minValue: 0m, maxValue: 100m),
        StrategyParameterDefinition.Create("BreakoutConfirmationBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "3", minValue: 1m, maxValue: 100m),
        StrategyParameterDefinition.Create("SetupExpiryBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "10", minValue: 1m, maxValue: 500m),
        StrategyParameterDefinition.Create("RetestToleranceAtrMultiple", StrategyParameterType.Number, required: false, defaultValue: "0.5", minValue: 0m, maxValue: 10m),
        StrategyParameterDefinition.Create("MomentumLookbackBars", StrategyParameterType.WholeNumber, required: false, defaultValue: "5", minValue: 1m, maxValue: 500m),
        StrategyParameterDefinition.Create("MinimumMomentumRateOfChangePercent", StrategyParameterType.Number, required: false, defaultValue: "2.0", minValue: 0m, maxValue: 1000m),
        StrategyParameterDefinition.Create("StopAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "1.5", minValue: 0.01m, maxValue: 10m),
        StrategyParameterDefinition.Create("TargetAtrMultiplier", StrategyParameterType.Number, required: false, defaultValue: "3.0", minValue: 0.01m, maxValue: 20m),
        StrategyParameterDefinition.Create("MinimumRewardToRiskRatio", StrategyParameterType.Number, required: false, defaultValue: "1.5", minValue: 0m, maxValue: 50m),
        StrategyParameterDefinition.Create("EstimatedRoundTripCostBasisPoints", StrategyParameterType.Number, required: false, defaultValue: "10", minValue: 0m, maxValue: 1000m),
        StrategyParameterDefinition.Create("MinimumRegimeConfidence", StrategyParameterType.Number, required: false, defaultValue: "0.3", minValue: 0m, maxValue: 1m),
        StrategyParameterDefinition.Create("RequestedQuantity", StrategyParameterType.Number, required: false, defaultValue: "1", minValue: 0.00000001m, maxValue: 1000000000m),
    ];

    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "BreakoutMomentum",
        new Version(1, 0),
        "TradingBot Platform",
        "Breakout, retest, and momentum strategy with compression, volume, relative strength, false-breakout controls, and setup expiry.",
        ParameterSchema,
        StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context)
    {
        Guard.AgainstNull(context, nameof(context));

        BreakoutMomentumTradePlan? plan = BuildPlan(context);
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

    private BreakoutMomentumTradePlan? BuildPlan(StrategyContext context)
    {
        if (context.Regime is not { } regime || regime.Regime is not (MarketRegime.Breakout or MarketRegime.Trending))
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

        if (context.Candles.Count == 0)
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
        if (atrValue <= 0m)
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
        decimal minimumBullishRsi = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumBullishRsi");
        decimal maximumBearishRsi = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MaximumBearishRsi");
        bool rsiConfirms = isBullish ? rsiValue >= minimumBullishRsi : rsiValue <= maximumBearishRsi;
        if (!rsiConfirms)
        {
            return null;
        }

        int volumeLookbackBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "VolumeLookbackBars");
        decimal minimumVolumeMultiple = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumVolumeMultiple");
        if (!HasSufficientVolume(context.Candles, volumeLookbackBars, minimumVolumeMultiple))
        {
            return null;
        }

        int compressionPeriod = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "CompressionPeriod");
        int compressionLookbackBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "CompressionLookbackBars");
        (decimal levelHigh, decimal levelLow)? compressionLevels = ComputeCompressionLevels(context.Candles, compressionPeriod, compressionLookbackBars);
        if (compressionLevels is not { } levels)
        {
            return null;
        }

        decimal maxCompressionAtrMultiple = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MaxCompressionAtrMultiple");
        if (levels.levelHigh - levels.levelLow > maxCompressionAtrMultiple * atrValue)
        {
            return null;
        }

        decimal level = isBullish ? levels.levelHigh : levels.levelLow;

        int confirmationBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "BreakoutConfirmationBars");
        int setupExpiryBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "SetupExpiryBars");

        BreakoutMomentumSetupType? setupType = null;
        if (TryFindQualifyingBreakout(context.Candles, level, isBullish, confirmationBars, setupExpiryBars, out int breakoutIndex))
        {
            decimal retestTolerance = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "RetestToleranceAtrMultiple");
            if (IsRetestResumption(context.Candles, breakoutIndex, level, isBullish, retestTolerance, atrValue))
            {
                setupType = BreakoutMomentumSetupType.Retest;
            }
            else if (isBullish ? lastCandle.Close > level : lastCandle.Close < level)
            {
                setupType = BreakoutMomentumSetupType.Breakout;
            }
        }

        if (setupType is null)
        {
            int momentumLookbackBars = (int)StrategyParameterReader.GetInteger(context.ParameterValues, Manifest.ParameterSchema, "MomentumLookbackBars");
            decimal minimumMomentumRateOfChangePercent = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "MinimumMomentumRateOfChangePercent");
            if (HasSufficientMomentum(context.Candles, isBullish, momentumLookbackBars, minimumMomentumRateOfChangePercent))
            {
                setupType = BreakoutMomentumSetupType.Momentum;
            }
        }

        if (setupType is null)
        {
            return null;
        }

        return TryBuildPlan(context, setupType.Value, regime, isBullish, lastCandle.Close, atrValue);
    }

    private BreakoutMomentumTradePlan? TryBuildPlan(
        StrategyContext context, BreakoutMomentumSetupType setupType, MarketRegimeClassification regime, bool isBullish, decimal entry, decimal atrValue)
    {
        decimal stopMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "StopAtrMultiplier");
        decimal targetMultiplier = StrategyParameterReader.GetDecimal(context.ParameterValues, Manifest.ParameterSchema, "TargetAtrMultiplier");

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
            $"{setupType} setup in a {regime.Regime} regime ({regime.TrendDirection}, confidence {regime.Confidence.Value:P0}). " +
            $"Entry {entry}, stop {stop}, target {target}, expected net edge {netEdge:0.####} " +
            $"({rewardToRisk:0.##}R after an estimated {costBasisPoints}bps round-trip cost).";

        return new BreakoutMomentumTradePlan(setupType, side, entry, stop, target, estimatedCost, netEdge, rewardToRisk, rationale);
    }

    private static (decimal High, decimal Low)? ComputeCompressionLevels(IReadOnlyList<Candle> candles, int compressionPeriod, int compressionLookbackBars)
    {
        int endExclusive = candles.Count - compressionLookbackBars;
        if (endExclusive < compressionPeriod)
        {
            return null;
        }

        List<Candle> priorWindow = [.. candles.Take(endExclusive)];
        IReadOnlyList<DonchianChannelPoint> donchian = DonchianChannel.Calculate(priorWindow, compressionPeriod);
        if (donchian.Count == 0)
        {
            return null;
        }

        return (donchian[^1].UpperChannel, donchian[^1].LowerChannel);
    }

    /// <summary>Finds the most recent same-direction breakout of <paramref name="level"/> whose
    /// confirmation window has genuinely elapsed within the given series (so
    /// <see cref="BreakoutSignal.IsConfirmed"/> reflects real forward-looking evidence, not the
    /// "insufficient trailing data defaults to confirmed" case) and which is still within
    /// <paramref name="setupExpiryBars"/> of the last candle — the false-breakout control and
    /// setup expiry, both in one scan.</summary>
    private static bool TryFindQualifyingBreakout(
        IReadOnlyList<Candle> candles, decimal level, bool isBullish, int confirmationBars, int setupExpiryBars, out int breakoutIndex)
    {
        breakoutIndex = -1;

        IReadOnlyList<BreakoutSignal> breakouts = BreakoutDetector.Detect(candles, level, confirmationBars);
        if (breakouts.Count == 0)
        {
            return false;
        }

        BreakoutDirection expectedDirection = isBullish ? BreakoutDirection.Upward : BreakoutDirection.Downward;
        Dictionary<Instant, int> indexByTimestamp = new(candles.Count);
        for (int i = 0; i < candles.Count; i++)
        {
            indexByTimestamp[candles[i].CloseTimeUtc] = i;
        }

        for (int i = breakouts.Count - 1; i >= 0; i--)
        {
            BreakoutSignal candidate = breakouts[i];
            if (candidate.Direction != expectedDirection || !candidate.IsConfirmed)
            {
                continue;
            }

            if (!indexByTimestamp.TryGetValue(candidate.Timestamp, out int candidateIndex))
            {
                continue;
            }

            if (candidateIndex + confirmationBars > candles.Count - 1)
            {
                continue;
            }

            int barsSinceBreakout = candles.Count - 1 - candidateIndex;
            if (barsSinceBreakout > setupExpiryBars)
            {
                continue;
            }

            breakoutIndex = candidateIndex;
            return true;
        }

        return false;
    }

    private static bool IsRetestResumption(
        IReadOnlyList<Candle> candles, int breakoutIndex, decimal level, bool isBullish, decimal toleranceAtrMultiple, decimal atrValue)
    {
        bool touchedLevel = false;
        for (int i = breakoutIndex + 1; i < candles.Count - 1; i++)
        {
            decimal distance = isBullish ? candles[i].Low - level : level - candles[i].High;
            if (distance <= toleranceAtrMultiple * atrValue)
            {
                touchedLevel = true;
                break;
            }
        }

        if (!touchedLevel)
        {
            return false;
        }

        Candle lastCandle = candles[^1];
        return isBullish ? lastCandle.Close > level : lastCandle.Close < level;
    }

    private static bool HasSufficientMomentum(IReadOnlyList<Candle> candles, bool isBullish, int lookbackBars, decimal minimumRateOfChangePercent)
    {
        if (candles.Count <= lookbackBars)
        {
            return false;
        }

        decimal recent = candles[^1].Close;
        decimal past = candles[^(1 + lookbackBars)].Close;
        if (past <= 0m)
        {
            return false;
        }

        decimal rateOfChangePercent = (recent - past) / past * 100m;
        return isBullish ? rateOfChangePercent >= minimumRateOfChangePercent : rateOfChangePercent <= -minimumRateOfChangePercent;
    }

    private static bool HasSufficientVolume(IReadOnlyList<Candle> candles, int lookbackBars, decimal minimumMultiple)
    {
        if (candles.Count <= lookbackBars)
        {
            return false;
        }

        decimal sum = 0m;
        for (int i = candles.Count - 1 - lookbackBars; i < candles.Count - 1; i++)
        {
            sum += candles[i].Volume;
        }

        decimal average = sum / lookbackBars;
        if (average <= 0m)
        {
            return false;
        }

        return candles[^1].Volume >= minimumMultiple * average;
    }
}
