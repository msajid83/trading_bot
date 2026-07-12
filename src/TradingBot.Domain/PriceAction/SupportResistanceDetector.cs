using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Groups swing lows into support levels and swing highs into resistance levels by clustering
/// nearby prices: swing points are sorted by price, then greedily merged into a running cluster
/// while each next point stays within <c>tolerancePercent</c> of the cluster's running average
/// price. A price gap beyond that tolerance starts a new cluster.
/// </summary>
public static class SupportResistanceDetector
{
    public static IReadOnlyList<SupportResistanceLevel> Detect(IReadOnlyList<SwingPoint> swings, decimal tolerancePercent = 0.5m)
    {
        Guard.AgainstNull(swings, nameof(swings));
        Guard.AgainstNegativeOrZero(tolerancePercent, nameof(tolerancePercent));

        List<SupportResistanceLevel> result = [];

        result.AddRange(ClusterByType(swings, SwingPointType.Low, SupportResistanceKind.Support, tolerancePercent));
        result.AddRange(ClusterByType(swings, SwingPointType.High, SupportResistanceKind.Resistance, tolerancePercent));

        return result;
    }

    private static List<SupportResistanceLevel> ClusterByType(
        IReadOnlyList<SwingPoint> swings, SwingPointType type, SupportResistanceKind kind, decimal tolerancePercent)
    {
        List<SwingPoint> typed = [.. swings.Where(s => s.Type == type).OrderBy(s => s.Price)];
        List<SupportResistanceLevel> result = [];

        int i = 0;
        while (i < typed.Count)
        {
            decimal sum = typed[i].Price;
            int count = 1;
            int j = i;

            while (j + 1 < typed.Count && WithinTolerance(sum / count, typed[j + 1].Price, tolerancePercent))
            {
                j++;
                sum += typed[j].Price;
                count++;
            }

            List<SwingPoint> group = typed.GetRange(i, count);
            result.Add(new SupportResistanceLevel(
                sum / count,
                kind,
                count,
                Instant.FromUtc(group.Min(s => s.Timestamp.Value)),
                Instant.FromUtc(group.Max(s => s.Timestamp.Value))));

            i = j + 1;
        }

        return result;
    }

    private static bool WithinTolerance(decimal reference, decimal candidate, decimal tolerancePercent) =>
        Math.Abs(candidate - reference) / reference <= tolerancePercent / 100m;
}
