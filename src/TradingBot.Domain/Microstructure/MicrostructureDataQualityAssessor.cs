using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Microstructure;

/// <summary>
/// Fail-closed confidence assessment for an order book snapshot: an empty side or a crossed book
/// (best bid at or above best ask) is <see cref="DataQualityLevel.Invalid"/> outright — nothing
/// downstream should trust signals computed from either. Otherwise, staleness (no update within
/// <c>staleThreshold</c>) and thin depth (fewer than <c>minimumLevels</c> on either side) each
/// degrade confidence by one step. This does not read the system clock itself — <c>nowUtc</c> is
/// supplied by the caller, consistent with the platform-wide "no direct system clock usage" rule.
/// </summary>
public static class MicrostructureDataQualityAssessor
{
    public static DataQualityAssessment Assess(
        IReadOnlyList<OrderBookLevel> bids,
        IReadOnlyList<OrderBookLevel> asks,
        Instant lastUpdateUtc,
        Instant nowUtc,
        TimeSpan staleThreshold,
        int minimumLevels = 5)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));
        Guard.AgainstNegativeOrZero(minimumLevels, nameof(minimumLevels));

        if (bids.Count == 0 || asks.Count == 0)
        {
            return new DataQualityAssessment(DataQualityLevel.Invalid, ["One or both sides of the order book are empty."]);
        }

        if (bids[0].Price >= asks[0].Price)
        {
            return new DataQualityAssessment(DataQualityLevel.Invalid, ["Order book is crossed (best bid is at or above best ask)."]);
        }

        List<string> issues = [];
        TimeSpan age = nowUtc.Value - lastUpdateUtc.Value;
        bool isStale = age > staleThreshold;
        bool isThin = bids.Count < minimumLevels || asks.Count < minimumLevels;

        if (isStale)
        {
            issues.Add($"Order book has not been updated for {age}, exceeding the {staleThreshold} staleness threshold.");
        }

        if (isThin)
        {
            issues.Add($"Order book has fewer than {minimumLevels} levels on one or both sides.");
        }

        DataQualityLevel level = (isStale, isThin) switch
        {
            (false, false) => DataQualityLevel.High,
            (true, true) => DataQualityLevel.Low,
            _ => DataQualityLevel.Medium,
        };

        return new DataQualityAssessment(level, issues);
    }
}
