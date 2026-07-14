using TradingBot.Application.TradeControl;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Resilience;

/// <summary>
/// Soak-style coverage for <see cref="TradeApprovalQueue"/> beyond
/// <c>TradeControl.TradeApprovalQueueTests</c>'s 20-item concurrency case: sustained enqueue
/// without a matching dequeue (an operator who has not yet acted on a large backlog of pending
/// approvals), and concurrent enqueue/dequeue racing on disjoint ids. This queue is deliberately
/// *not* capacity-bounded — unlike <c>Notifications.AlertHistory</c> or
/// <c>Account.UserDataEventDeduplicator</c>, silently evicting a trade awaiting operator sign-off
/// would be a safety defect, not a memory optimization — so these tests assert data-integrity
/// under sustained load, not boundedness.
/// </summary>
public sealed class TradeApprovalQueueSoakTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static TradeIntent ApprovedIntent(int index)
    {
        TradeIntent intent = TradeIntent.Create(
            $"Strategy{index}", BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Test rationale.", At, Price.Create(50_000m));
        intent.SubmitForRiskEvaluation(At);
        intent.Approve(At, "Approved for test.");
        return intent;
    }

    private static PendingApproval Approval(TradeIntent intent) =>
        new(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At);

    // ---- Soak: sustained enqueue without dequeue, at real production volume ----

    [Fact]
    public void Enqueue_5000DistinctIntentsWithoutAnyDequeue_AllRemainPendingWithoutLossOrCorruption()
    {
        var sut = new TradeApprovalQueue();
        List<TradeIntent> intents = [.. Enumerable.Range(0, 5000).Select(ApprovedIntent)];

        foreach (TradeIntent intent in intents)
        {
            sut.Enqueue(Approval(intent));
        }

        IReadOnlyList<TradeIntent> pending = sut.GetPendingIntents();
        pending.Should().HaveCount(5000);
        pending.Select(i => i.Id).Should().OnlyHaveUniqueItems();
        pending.Should().Contain(intents);
    }

    [Fact]
    public void Enqueue_5000DistinctIntentsConcurrently_AllRemainPendingWithoutLossOrCorruption()
    {
        var sut = new TradeApprovalQueue();
        List<TradeIntent> intents = [.. Enumerable.Range(0, 5000).Select(ApprovedIntent)];

        Parallel.ForEach(intents, intent => sut.Enqueue(Approval(intent)));

        sut.GetPendingIntents().Should().HaveCount(5000);
    }

    // ---- Recovery: dequeuing the entire backlog leaves the queue empty and consistent ----

    [Fact]
    public void DequeueEverySingleEntry_InScrambledOrder_LeavesTheQueueEmpty()
    {
        var sut = new TradeApprovalQueue();
        List<TradeIntent> intents = [.. Enumerable.Range(0, 2000).Select(ApprovedIntent)];
        foreach (TradeIntent intent in intents)
        {
            sut.Enqueue(Approval(intent));
        }

        List<TradeIntentId> scrambledIds = [.. intents.Select(i => i.Id).OrderBy(_ => Guid.NewGuid())];
        foreach (TradeIntentId id in scrambledIds)
        {
            sut.Dequeue(id);
        }

        sut.GetPendingIntents().Should().BeEmpty();
    }

    // ---- Concurrency: interleaved enqueue and dequeue on disjoint ids never corrupts state ----

    [Fact]
    public async Task ConcurrentEnqueueAndDequeueOnDisjointIds_NeverThrowsAndEndsConsistent()
    {
        var sut = new TradeApprovalQueue();
        List<TradeIntent> preloaded = [.. Enumerable.Range(0, 1000).Select(ApprovedIntent)];
        foreach (TradeIntent intent in preloaded)
        {
            sut.Enqueue(Approval(intent));
        }

        List<TradeIntent> newIntents = [.. Enumerable.Range(1000, 1000).Select(ApprovedIntent)];

        Task dequeueTask = Task.Run(() =>
        {
            foreach (TradeIntent intent in preloaded)
            {
                sut.Dequeue(intent.Id);
            }
        });
        Task enqueueTask = Task.Run(() =>
        {
            foreach (TradeIntent intent in newIntents)
            {
                sut.Enqueue(Approval(intent));
            }
        });

        await Task.WhenAll(dequeueTask, enqueueTask);

        IReadOnlyList<TradeIntent> pending = sut.GetPendingIntents();
        pending.Should().HaveCount(1000);
        pending.Select(i => i.Id).Should().BeEquivalentTo(newIntents.Select(i => i.Id));
    }
}
