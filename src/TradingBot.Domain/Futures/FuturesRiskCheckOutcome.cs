using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Futures;

/// <summary>The verdict of exactly one <see cref="FuturesRiskCheckKind"/> — the futures analog of
/// <c>Risk.RiskCheckOutcome</c>.</summary>
public sealed record FuturesRiskCheckOutcome
{
    private FuturesRiskCheckOutcome(FuturesRiskCheckKind kind, bool passed, FuturesRiskRejectionReason? reason, string explanation)
    {
        Kind = kind;
        Passed = passed;
        Reason = reason;
        Explanation = explanation;
    }

    public FuturesRiskCheckKind Kind { get; }

    public bool Passed { get; }

    /// <summary><see langword="null"/> when <see cref="Passed"/> is <see langword="true"/>.</summary>
    public FuturesRiskRejectionReason? Reason { get; }

    public string Explanation { get; }

    public static FuturesRiskCheckOutcome Pass(FuturesRiskCheckKind kind, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new FuturesRiskCheckOutcome(kind, passed: true, reason: null, explanation);
    }

    public static FuturesRiskCheckOutcome Fail(FuturesRiskCheckKind kind, FuturesRiskRejectionReason reason, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new FuturesRiskCheckOutcome(kind, passed: false, reason, explanation);
    }
}
