using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Risk;

/// <summary>
/// The verdict of exactly one <see cref="PreTradeRiskCheckKind"/> against one
/// <see cref="PreTradeRiskContext"/>. <see cref="PreTradeRiskEngine"/> collects one of these per
/// category and folds them into a single <see cref="RiskDecision"/> — this is the
/// per-check-grain evidence behind that final verdict, kept around so the operator-facing
/// explanation can name exactly which categories passed and which did not.
/// </summary>
public sealed record RiskCheckOutcome
{
    private RiskCheckOutcome(
        PreTradeRiskCheckKind kind, bool passed, RiskRejectionReason? reason, string explanation)
    {
        Kind = kind;
        Passed = passed;
        Reason = reason;
        Explanation = explanation;
    }

    public PreTradeRiskCheckKind Kind { get; }

    public bool Passed { get; }

    /// <summary><see langword="null"/> when <see cref="Passed"/> is <see langword="true"/>.</summary>
    public RiskRejectionReason? Reason { get; }

    public string Explanation { get; }

    public static RiskCheckOutcome Pass(PreTradeRiskCheckKind kind, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new RiskCheckOutcome(kind, passed: true, reason: null, explanation);
    }

    public static RiskCheckOutcome Fail(PreTradeRiskCheckKind kind, RiskRejectionReason reason, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new RiskCheckOutcome(kind, passed: false, reason, explanation);
    }
}
