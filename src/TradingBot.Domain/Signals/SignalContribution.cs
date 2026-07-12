namespace TradingBot.Domain.Signals;

/// <summary>
/// One signal reading's fate within a <see cref="CompositeScore"/> — included with its resolved
/// weight and effective contribution, or excluded with a stated reason (unregistered source,
/// stale, or invalidated). This is the per-signal half of "explainable composite scoring": every
/// entry in <see cref="CompositeScore.Contributions"/> answers "why did (or didn't) this signal
/// affect the result, and by how much."
/// </summary>
public sealed record SignalContribution
{
    private SignalContribution(
        SignalSourceId sourceId, decimal score, decimal confidence, decimal? weight, decimal? weightedContribution,
        bool included, string? exclusionReason)
    {
        SourceId = sourceId;
        Score = score;
        Confidence = confidence;
        Weight = weight;
        WeightedContribution = weightedContribution;
        Included = included;
        ExclusionReason = exclusionReason;
    }

    public SignalSourceId SourceId { get; }

    public decimal Score { get; }

    public decimal Confidence { get; }

    public decimal? Weight { get; }

    public decimal? WeightedContribution { get; }

    public bool Included { get; }

    public string? ExclusionReason { get; }

    public static SignalContribution IncludedContribution(
        SignalSourceId sourceId, decimal score, decimal confidence, decimal weight, decimal weightedContribution) =>
        new(sourceId, score, confidence, weight, weightedContribution, included: true, exclusionReason: null);

    public static SignalContribution ExcludedContribution(SignalSourceId sourceId, decimal score, decimal confidence, string reason) =>
        new(sourceId, score, confidence, weight: null, weightedContribution: null, included: false, exclusionReason: reason);
}
