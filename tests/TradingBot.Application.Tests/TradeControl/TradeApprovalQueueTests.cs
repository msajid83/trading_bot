using TradingBot.Application.TradeControl;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.TradeControl;

/// <summary>Coverage for <see cref="TradeApprovalQueue"/>.</summary>
public sealed class TradeApprovalQueueTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static TradeIntent ApprovedIntent(string strategy = "TestStrategy")
    {
        TradeIntent intent = TradeIntent.Create(strategy, BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Test rationale.", At, Price.Create(50_000m));
        intent.SubmitForRiskEvaluation(At);
        intent.Approve(At, "Approved for test.");
        return intent;
    }

    private static PendingApproval Approval(TradeIntent intent) =>
        new(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At);

    // ---- Normal ----

    [Fact]
    public void Enqueue_ApprovedIntent_AppearsInPendingList()
    {
        var sut = new TradeApprovalQueue();
        TradeIntent intent = ApprovedIntent();

        sut.Enqueue(Approval(intent));

        sut.GetPendingIntents().Should().ContainSingle().Which.Should().Be(intent);
    }

    [Fact]
    public void Dequeue_ExistingEntry_RemovesItAndReturnsTheApproval()
    {
        var sut = new TradeApprovalQueue();
        TradeIntent intent = ApprovedIntent();
        sut.Enqueue(Approval(intent));

        PendingApproval dequeued = sut.Dequeue(intent.Id);

        dequeued.Intent.Should().Be(intent);
        sut.GetPendingIntents().Should().BeEmpty();
    }

    // ---- Boundary: multiple entries ----

    [Fact]
    public void GetPendingIntents_MultipleEntries_ReturnsAll()
    {
        var sut = new TradeApprovalQueue();
        TradeIntent first = ApprovedIntent("StrategyA");
        TradeIntent second = ApprovedIntent("StrategyB");
        sut.Enqueue(Approval(first));
        sut.Enqueue(Approval(second));

        sut.GetPendingIntents().Should().HaveCount(2);
    }

    // ---- Failure ----

    [Fact]
    public void Enqueue_IntentNotRiskApproved_Throws()
    {
        var sut = new TradeApprovalQueue();
        TradeIntent unapproved = TradeIntent.Create("TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Test.", At, Price.Create(50_000m));

        Action act = () => sut.Enqueue(Approval(unapproved));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Dequeue_UnknownId_Throws()
    {
        var sut = new TradeApprovalQueue();

        Action act = () => sut.Dequeue(TradeIntentId.NewId());

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void Enqueue_NullApproval_Throws()
    {
        var sut = new TradeApprovalQueue();

        Action act = () => sut.Enqueue(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Enqueue_ManyParallelDistinctIntents_AllSucceedWithoutCorruption()
    {
        var sut = new TradeApprovalQueue();
        List<TradeIntent> intents = [.. Enumerable.Range(0, 20).Select(i => ApprovedIntent($"Strategy{i}"))];

        Parallel.ForEach(intents, intent => sut.Enqueue(Approval(intent)));

        sut.GetPendingIntents().Should().HaveCount(20);
    }

    // ---- Recovery: an entry once dequeued cannot be dequeued again ----

    [Fact]
    public void Dequeue_CalledTwiceForSameId_SecondCallThrows()
    {
        var sut = new TradeApprovalQueue();
        TradeIntent intent = ApprovedIntent();
        sut.Enqueue(Approval(intent));
        sut.Dequeue(intent.Id);

        Action act = () => sut.Dequeue(intent.Id);

        act.Should().Throw<KeyNotFoundException>();
    }
}
