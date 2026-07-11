using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Tests.Risk;

public sealed class RiskDecisionTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Approve_ProducesApprovedOutcomeWithNoReasons()
    {
        RiskDecision decision = RiskDecision.Approve(TradeIntentId.NewId(), "Within limits.", Now());

        decision.Outcome.Should().Be(RiskDecisionOutcome.Approved);
        decision.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Reject_WithoutReasons_Throws()
    {
        Action act = () => RiskDecision.Reject(TradeIntentId.NewId(), [], "no reasons given", Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Reject_WithReasons_CarriesThemThrough()
    {
        RiskDecision decision = RiskDecision.Reject(
            TradeIntentId.NewId(),
            [RiskRejectionReason.ExceedsDrawdownLimit, RiskRejectionReason.StaleMarketData],
            "Two independent limits breached.",
            Now());

        decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        decision.Reasons.Should().BeEquivalentTo(
        [
            RiskRejectionReason.ExceedsDrawdownLimit,
            RiskRejectionReason.StaleMarketData,
        ]);
    }

    [Fact]
    public void RequireManualApproval_ProducesThatOutcome()
    {
        RiskDecision decision = RiskDecision.RequireManualApproval(
            TradeIntentId.NewId(),
            "Order size exceeds the auto-approval threshold.",
            Now());

        decision.Outcome.Should().Be(RiskDecisionOutcome.RequiresManualApproval);
    }

    [Fact]
    public void Approve_WithBlankExplanation_Throws()
    {
        Action act = () => RiskDecision.Approve(TradeIntentId.NewId(), " ", Now());

        act.Should().Throw<ArgumentException>();
    }
}
