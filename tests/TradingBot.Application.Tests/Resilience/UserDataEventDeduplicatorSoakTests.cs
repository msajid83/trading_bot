using TradingBot.Application.Account;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Resilience;

/// <summary>Sustained-load coverage for <see cref="UserDataEventDeduplicator"/> beyond
/// <c>Account.UserDataEventDeduplicatorTests</c>'s small-scale cases — a burst of thousands of
/// events with heavy duplication (the exact "occasional redelivery around a reconnect" scenario
/// the type's own doc comment names), and the bounded-capacity eviction boundary under sustained
/// throughput.</summary>
public sealed class UserDataEventDeduplicatorSoakTests
{
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Instant Base = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static BalanceUpdateEvent Event(int index) =>
        BalanceUpdateEvent.Create(Instant.FromUtc(Base.Value.AddSeconds(index)), Usdt, index, Base);

    // ---- Soak: a large burst with heavy duplication ----

    [Fact]
    public void IsDuplicate_5000EventsHalfDuplicated_FlagsExactlyTheDuplicatesAndNothingElse()
    {
        var sut = new UserDataEventDeduplicator(capacity: 10_000);
        int uniqueFirstSeen = 0;
        int duplicatesFlagged = 0;

        for (int i = 0; i < 5000; i++)
        {
            BalanceUpdateEvent original = Event(i);

            if (!sut.IsDuplicate(original))
            {
                uniqueFirstSeen++;
            }

            // Immediately redeliver the same event — the realistic "reconnect redelivery" shape.
            if (sut.IsDuplicate(Event(i)))
            {
                duplicatesFlagged++;
            }
        }

        uniqueFirstSeen.Should().Be(5000);
        duplicatesFlagged.Should().Be(5000);
    }

    [Fact]
    public void IsDuplicate_ScrambledRedeliveryBurst_StillDetectsEveryDuplicateRegardlessOfOrder()
    {
        var sut = new UserDataEventDeduplicator(capacity: 10_000);
        List<BalanceUpdateEvent> originals = [.. Enumerable.Range(0, 1000).Select(Event)];
        List<BalanceUpdateEvent> shuffled = [.. originals.OrderBy(_ => Guid.NewGuid())];

        foreach (BalanceUpdateEvent e in originals)
        {
            sut.IsDuplicate(e).Should().BeFalse();
        }

        // Redelivered in a scrambled order, as a real reconnect replay might arrive.
        foreach (BalanceUpdateEvent e in shuffled)
        {
            sut.IsDuplicate(e).Should().BeTrue();
        }
    }

    // ---- Boundary: bounded-capacity eviction under sustained throughput ----

    [Fact]
    public void IsDuplicate_SustainedThroughputBeyondCapacity_EvictsOldestAndStaysBoundedInMemory()
    {
        const int capacity = 100;
        var sut = new UserDataEventDeduplicator(capacity);

        // Push far more distinct events through than capacity — memory must stay flat (the
        // internal structures are capacity-bounded by construction), not grow with total events
        // seen.
        for (int i = 0; i < 10_000; i++)
        {
            sut.IsDuplicate(Event(i)).Should().BeFalse("every event in this run is distinct");
        }

        // The very first event, long since evicted, is treated as new again — proof the window
        // actually evicted rather than silently growing unbounded.
        sut.IsDuplicate(Event(0)).Should().BeFalse();

        // A recently-seen event (within the last `capacity` insertions) is still recognized.
        sut.IsDuplicate(Event(9999)).Should().BeTrue();
    }

    // ---- Concurrency: many threads racing on overlapping event sets ----

    [Fact]
    public void IsDuplicate_ManyConcurrentThreadsRacingOnTheSameEvents_ExactlyOneWinnerPerEvent()
    {
        var sut = new UserDataEventDeduplicator(capacity: 1000);
        var results = new System.Collections.Concurrent.ConcurrentBag<bool>();

        Parallel.For(0, 500, i =>
        {
            BalanceUpdateEvent shared = Event(i % 50);
            results.Add(sut.IsDuplicate(shared));
        });

        // 50 distinct events, each submitted 10 times concurrently: exactly 50 "not duplicate"
        // results should ever occur across the whole run, regardless of thread interleaving.
        results.Count(isDuplicate => !isDuplicate).Should().Be(50);
    }
}
