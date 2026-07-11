using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.TradeIntents;

public sealed class TradeIntentTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static TradeIntent CreateIntent() =>
        TradeIntent.Create(
            "TrendFollowing-v1",
            Symbol.Create("BTCUSDT"),
            TradeSide.Buy,
            Quantity.Create(0.01m),
            "20/50 EMA bullish cross with volume confirmation.",
            Now());

    [Fact]
    public void Create_StartsProposed()
    {
        TradeIntent intent = CreateIntent();

        intent.State.Should().Be(TradeIntentState.Proposed);
    }

    [Fact]
    public void Create_WithBlankRationale_Throws()
    {
        Action act = () => TradeIntent.Create(
            "TrendFollowing-v1",
            Symbol.Create("BTCUSDT"),
            TradeSide.Buy,
            Quantity.Create(0.01m),
            rationale: "   ",
            Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FullApprovalLifecycle_TransitionsThroughPendingRiskEvaluation()
    {
        TradeIntent intent = CreateIntent();

        intent.SubmitForRiskEvaluation(Now());
        intent.Approve(Now(), "Within risk limits.");

        intent.State.Should().Be(TradeIntentState.Approved);
        intent.History.Should().HaveCount(2);
    }

    [Fact]
    public void Approve_DirectlyFromProposed_Throws()
    {
        // The risk engine is the final authority for every order — an intent can never skip
        // PendingRiskEvaluation on its way to Approved.
        TradeIntent intent = CreateIntent();

        Action act = () => intent.Approve(Now(), "shortcut");

        act.Should().Throw<InvalidStateTransitionException>();
        intent.State.Should().Be(TradeIntentState.Proposed);
    }

    [Fact]
    public void Reject_FromPendingRiskEvaluation_Succeeds()
    {
        TradeIntent intent = CreateIntent();
        intent.SubmitForRiskEvaluation(Now());

        intent.Reject(Now(), "Exceeds position limit.");

        intent.State.Should().Be(TradeIntentState.Rejected);
    }

    [Fact]
    public void Discard_ApprovedButUnexecutedIntent_Succeeds()
    {
        TradeIntent intent = CreateIntent();
        intent.SubmitForRiskEvaluation(Now());
        intent.Approve(Now(), "Within risk limits.");

        intent.Discard(Now(), "Execution window closed.");

        intent.State.Should().Be(TradeIntentState.Discarded);
    }

    [Fact]
    public void Reject_AfterRejected_Throws()
    {
        TradeIntent intent = CreateIntent();
        intent.SubmitForRiskEvaluation(Now());
        intent.Reject(Now(), "Exceeds position limit.");

        Action act = () => intent.Reject(Now(), "again");

        act.Should().Throw<InvalidStateTransitionException>();
    }
}
