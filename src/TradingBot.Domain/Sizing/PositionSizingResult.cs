using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Sizing;

/// <summary>
/// The outcome of one <see cref="PositionSizingEngine.Determine"/> call. <see cref="IsRejected"/>
/// is <see langword="true"/> whenever no safe, non-zero, exchange-valid quantity remains after
/// every limit and rounding rule has been applied — <see cref="ApprovedQuantity"/> is then
/// <see langword="null"/> rather than a zero <see cref="Quantity"/> (which cannot itself be
/// constructed, by <see cref="Quantity"/>'s own invariant). <see cref="LimitingFactors"/> records,
/// in application order, every rule that reduced the size below what the raw sizing method alone
/// would have produced — the sizing-engine half of this platform's "explainable trades"
/// requirement.
/// </summary>
public sealed record PositionSizingResult
{
    private PositionSizingResult(
        Quantity? approvedQuantity,
        PositionSizingMethod method,
        bool isRejected,
        IReadOnlyList<string> limitingFactors,
        string explanation)
    {
        ApprovedQuantity = approvedQuantity;
        Method = method;
        IsRejected = isRejected;
        LimitingFactors = limitingFactors;
        Explanation = explanation;
    }

    /// <summary><see langword="null"/> when <see cref="IsRejected"/> is <see langword="true"/>.</summary>
    public Quantity? ApprovedQuantity { get; }

    public PositionSizingMethod Method { get; }

    public bool IsRejected { get; }

    public IReadOnlyList<string> LimitingFactors { get; }

    public string Explanation { get; }

    public static PositionSizingResult Sized(
        Quantity approvedQuantity, PositionSizingMethod method, IReadOnlyList<string> limitingFactors, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new PositionSizingResult(approvedQuantity, method, isRejected: false, limitingFactors, explanation);
    }

    public static PositionSizingResult Reject(PositionSizingMethod method, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new PositionSizingResult(null, method, isRejected: true, [], explanation);
    }
}
