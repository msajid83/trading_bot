using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Risk;

/// <summary>
/// The risk engine's immutable verdict on a single <see cref="TradeIntent"/>. This is a
/// point-in-time snapshot, not a lifecycle entity — a decision does not itself transition
/// through states; a new evaluation produces a new <see cref="RiskDecision"/>. The
/// non-negotiable rule "the risk engine is final authority for every order" means an approved
/// <see cref="TradeIntent"/> must always have a corresponding <see cref="RiskDecision"/> with
/// <see cref="Outcome"/> of <see cref="RiskDecisionOutcome.Approved"/> or
/// <see cref="RiskDecisionOutcome.RequiresManualApproval"/> (subsequently confirmed) on record.
/// </summary>
public sealed record RiskDecision
{
    private RiskDecision(
        TradeIntentId tradeIntentId,
        RiskDecisionOutcome outcome,
        IReadOnlyList<RiskRejectionReason> reasons,
        string explanation,
        Instant decidedAtUtc)
    {
        TradeIntentId = tradeIntentId;
        Outcome = outcome;
        Reasons = reasons;
        Explanation = explanation;
        DecidedAtUtc = decidedAtUtc;
    }

    public TradeIntentId TradeIntentId { get; }

    public RiskDecisionOutcome Outcome { get; }

    /// <summary>Empty when <see cref="Outcome"/> is <see cref="RiskDecisionOutcome.Approved"/>.</summary>
    public IReadOnlyList<RiskRejectionReason> Reasons { get; }

    /// <summary>Human-readable explanation shown to the operator, satisfying the UI/UX
    /// standard's "show rejected-trade reasons" requirement.</summary>
    public string Explanation { get; }

    public Instant DecidedAtUtc { get; }

    public static RiskDecision Approve(TradeIntentId tradeIntentId, string explanation, Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new RiskDecision(tradeIntentId, RiskDecisionOutcome.Approved, [], explanation, decidedAtUtc);
    }

    public static RiskDecision RequireManualApproval(
        TradeIntentId tradeIntentId,
        string explanation,
        Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new RiskDecision(
            tradeIntentId,
            RiskDecisionOutcome.RequiresManualApproval,
            [],
            explanation,
            decidedAtUtc);
    }

    public static RiskDecision Reject(
        TradeIntentId tradeIntentId,
        IReadOnlyList<RiskRejectionReason> reasons,
        string explanation,
        Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));

        if (reasons is null || reasons.Count == 0)
        {
            throw new ArgumentException("A rejection must carry at least one reason.", nameof(reasons));
        }

        return new RiskDecision(tradeIntentId, RiskDecisionOutcome.Rejected, reasons, explanation, decidedAtUtc);
    }
}
