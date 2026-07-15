using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;

namespace TradingBot.Domain.Futures;

/// <summary><see cref="FuturesPreTradeRiskEngine"/>'s immutable verdict on one
/// <see cref="FuturesOrderRequest"/> — the futures analog of <c>Risk.RiskDecision</c>. Reuses
/// <see cref="RiskDecisionOutcome"/> directly rather than minting a duplicate three-value enum.</summary>
public sealed record FuturesRiskDecision
{
    private FuturesRiskDecision(
        RiskDecisionOutcome outcome, IReadOnlyList<FuturesRiskRejectionReason> reasons, string explanation, Instant decidedAtUtc)
    {
        Outcome = outcome;
        Reasons = reasons;
        Explanation = explanation;
        DecidedAtUtc = decidedAtUtc;
    }

    public RiskDecisionOutcome Outcome { get; }

    /// <summary>Empty when <see cref="Outcome"/> is <see cref="RiskDecisionOutcome.Approved"/>.</summary>
    public IReadOnlyList<FuturesRiskRejectionReason> Reasons { get; }

    public string Explanation { get; }

    public Instant DecidedAtUtc { get; }

    public static FuturesRiskDecision Approve(string explanation, Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new FuturesRiskDecision(RiskDecisionOutcome.Approved, [], explanation, decidedAtUtc);
    }

    public static FuturesRiskDecision Reject(IReadOnlyList<FuturesRiskRejectionReason> reasons, string explanation, Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));

        if (reasons is null || reasons.Count == 0)
        {
            throw new ArgumentException("A rejection must carry at least one reason.", nameof(reasons));
        }

        return new FuturesRiskDecision(RiskDecisionOutcome.Rejected, reasons, explanation, decidedAtUtc);
    }
}
