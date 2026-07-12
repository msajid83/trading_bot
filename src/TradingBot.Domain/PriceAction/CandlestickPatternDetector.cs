using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Detects the classic single/two/three-candle reversal and indecision patterns. A candle can
/// match more than one pattern (e.g. a doji whose body sits exactly at the top of its range also
/// satisfies the hammer shape) — every match is reported, not just the first. Hammer/HangingMan
/// and InvertedHammer/ShootingStar are geometrically identical shapes that differ only by whether
/// they follow a prior downtrend or uptrend; this detector reads that context from a simple
/// average-close comparison over <c>trendLookback</c> preceding bars rather than ignoring it (an
/// ignoring-context detector could not tell a bullish hammer from a bearish hanging man at all).
/// </summary>
public static class CandlestickPatternDetector
{
    public static IReadOnlyList<CandlestickPatternMatch> Detect(IReadOnlyList<Candle> candles, int trendLookback = 5)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(trendLookback, nameof(trendLookback));

        List<CandlestickPatternMatch> result = [];

        for (int i = 0; i < candles.Count; i++)
        {
            Candle current = candles[i];

            if (IsDoji(current))
            {
                result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.Doji, PatternBias.Neutral));
            }

            if (IsSmallBodyNearTop(current))
            {
                if (IsPriorTrendDown(candles, i, trendLookback))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.Hammer, PatternBias.Bullish));
                }
                else if (IsPriorTrendUp(candles, i, trendLookback))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.HangingMan, PatternBias.Bearish));
                }
            }

            if (IsSmallBodyNearBottom(current))
            {
                if (IsPriorTrendDown(candles, i, trendLookback))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.InvertedHammer, PatternBias.Bullish));
                }
                else if (IsPriorTrendUp(candles, i, trendLookback))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.ShootingStar, PatternBias.Bearish));
                }
            }

            if (i >= 1)
            {
                Candle prior = candles[i - 1];

                if (IsBullishEngulfing(prior, current))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.BullishEngulfing, PatternBias.Bullish));
                }

                if (IsBearishEngulfing(prior, current))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.BearishEngulfing, PatternBias.Bearish));
                }

                if (IsContainedWithin(prior, current))
                {
                    if (prior.Close < prior.Open)
                    {
                        result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.BullishHarami, PatternBias.Bullish));
                    }
                    else if (prior.Close > prior.Open)
                    {
                        result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.BearishHarami, PatternBias.Bearish));
                    }
                }
            }

            if (i >= 2)
            {
                Candle first = candles[i - 2];
                Candle second = candles[i - 1];

                if (IsMorningStar(first, second, current))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.MorningStar, PatternBias.Bullish));
                }

                if (IsEveningStar(first, second, current))
                {
                    result.Add(new CandlestickPatternMatch(current.CloseTimeUtc, CandlestickPatternKind.EveningStar, PatternBias.Bearish));
                }
            }
        }

        return result;
    }

    private static bool IsDoji(Candle candle, decimal maxBodyRatio = 0.1m)
    {
        decimal range = candle.High - candle.Low;
        if (range == 0m)
        {
            return false;
        }

        decimal body = Math.Abs(candle.Close - candle.Open);
        return body / range <= maxBodyRatio;
    }

    private static bool IsSmallBodyNearTop(Candle candle, decimal maxBodyRatio = 0.3m, decimal minLowerWickToBodyRatio = 2m)
    {
        decimal range = candle.High - candle.Low;
        if (range == 0m)
        {
            return false;
        }

        decimal body = Math.Abs(candle.Close - candle.Open);
        decimal upperWick = candle.High - Math.Max(candle.Open, candle.Close);
        decimal lowerWick = Math.Min(candle.Open, candle.Close) - candle.Low;

        return body <= maxBodyRatio * range && lowerWick >= minLowerWickToBodyRatio * body && upperWick <= body;
    }

    private static bool IsSmallBodyNearBottom(Candle candle, decimal maxBodyRatio = 0.3m, decimal minUpperWickToBodyRatio = 2m)
    {
        decimal range = candle.High - candle.Low;
        if (range == 0m)
        {
            return false;
        }

        decimal body = Math.Abs(candle.Close - candle.Open);
        decimal upperWick = candle.High - Math.Max(candle.Open, candle.Close);
        decimal lowerWick = Math.Min(candle.Open, candle.Close) - candle.Low;

        return body <= maxBodyRatio * range && upperWick >= minUpperWickToBodyRatio * body && lowerWick <= body;
    }

    private static bool IsLargeBody(Candle candle, decimal minBodyRatio = 0.6m)
    {
        decimal range = candle.High - candle.Low;
        if (range == 0m)
        {
            return false;
        }

        decimal body = Math.Abs(candle.Close - candle.Open);
        return body / range >= minBodyRatio;
    }

    private static bool IsSmallBody(Candle candle, decimal maxBodyRatio = 0.3m)
    {
        decimal range = candle.High - candle.Low;
        if (range == 0m)
        {
            return true;
        }

        decimal body = Math.Abs(candle.Close - candle.Open);
        return body / range <= maxBodyRatio;
    }

    private static bool IsBullishEngulfing(Candle prior, Candle current) =>
        prior.Close < prior.Open && current.Close > current.Open &&
        current.Open <= prior.Close && current.Close >= prior.Open;

    private static bool IsBearishEngulfing(Candle prior, Candle current) =>
        prior.Close > prior.Open && current.Close < current.Open &&
        current.Open >= prior.Close && current.Close <= prior.Open;

    private static bool IsContainedWithin(Candle prior, Candle current)
    {
        decimal priorBodyHigh = Math.Max(prior.Open, prior.Close);
        decimal priorBodyLow = Math.Min(prior.Open, prior.Close);
        decimal currentBodyHigh = Math.Max(current.Open, current.Close);
        decimal currentBodyLow = Math.Min(current.Open, current.Close);

        return currentBodyHigh <= priorBodyHigh && currentBodyLow >= priorBodyLow;
    }

    private static bool IsMorningStar(Candle first, Candle second, Candle third) =>
        first.Close < first.Open && IsLargeBody(first) &&
        IsSmallBody(second) &&
        third.Close > third.Open && IsLargeBody(third) &&
        third.Close > (first.Open + first.Close) / 2m;

    private static bool IsEveningStar(Candle first, Candle second, Candle third) =>
        first.Close > first.Open && IsLargeBody(first) &&
        IsSmallBody(second) &&
        third.Close < third.Open && IsLargeBody(third) &&
        third.Close < (first.Open + first.Close) / 2m;

    private static decimal AverageClose(IReadOnlyList<Candle> candles, int fromIndexInclusive, int toIndexInclusive)
    {
        decimal sum = 0m;
        int count = 0;

        for (int i = fromIndexInclusive; i <= toIndexInclusive; i++)
        {
            sum += candles[i].Close;
            count++;
        }

        return sum / count;
    }

    private static bool IsPriorTrendDown(IReadOnlyList<Candle> candles, int index, int trendLookback) =>
        index >= trendLookback && candles[index].Close < AverageClose(candles, index - trendLookback, index - 1);

    private static bool IsPriorTrendUp(IReadOnlyList<Candle> candles, int index, int trendLookback) =>
        index >= trendLookback && candles[index].Close > AverageClose(candles, index - trendLookback, index - 1);
}
