using TradingBot.Application.Account;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Account;

public sealed class UserDataEventDeduplicatorTests
{
    private static Instant At(int secondsFromEpoch) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(secondsFromEpoch));

    private static BalanceUpdateEvent Event(int secondsFromEpoch, decimal delta = 1m) =>
        BalanceUpdateEvent.Create(At(secondsFromEpoch), Asset.Create("BTC"), delta, At(secondsFromEpoch));

    [Fact]
    public void IsDuplicate_FirstOccurrence_ReturnsFalse()
    {
        var sut = new UserDataEventDeduplicator();

        sut.IsDuplicate(Event(1)).Should().BeFalse();
    }

    [Fact]
    public void IsDuplicate_ExactRedelivery_ReturnsTrue()
    {
        var sut = new UserDataEventDeduplicator();
        BalanceUpdateEvent evt = Event(1);

        sut.IsDuplicate(evt);

        sut.IsDuplicate(evt).Should().BeTrue();
    }

    [Fact]
    public void IsDuplicate_StructurallyIdenticalButSeparateInstance_ReturnsTrue()
    {
        // Redelivery over the wire produces a new object, not the same reference — dedup must be
        // by value equality, not reference equality.
        var sut = new UserDataEventDeduplicator();
        sut.IsDuplicate(Event(1, 5m));

        sut.IsDuplicate(Event(1, 5m)).Should().BeTrue();
    }

    [Fact]
    public void IsDuplicate_DifferentEvent_ReturnsFalse()
    {
        var sut = new UserDataEventDeduplicator();
        sut.IsDuplicate(Event(1));

        sut.IsDuplicate(Event(2)).Should().BeFalse();
    }

    [Fact]
    public void IsDuplicate_AfterCapacityExceeded_ForgetsTheOldestEntry()
    {
        var sut = new UserDataEventDeduplicator(capacity: 2);
        sut.IsDuplicate(Event(1));
        sut.IsDuplicate(Event(2));
        sut.IsDuplicate(Event(3)); // evicts Event(1)

        // Event(1) was evicted, so it is reported as "not a duplicate" if seen again.
        sut.IsDuplicate(Event(1)).Should().BeFalse();
    }

    [Fact]
    public async Task DeduplicateAsync_FiltersOutRepeatedEvents()
    {
        var sut = new UserDataEventDeduplicator();

        async IAsyncEnumerable<Domain.Account.UserDataEvent> Source()
        {
            yield return Event(1);
            yield return Event(1);
            yield return Event(2);
            await Task.CompletedTask;
        }

        List<Domain.Account.UserDataEvent> results = [];
        await foreach (Domain.Account.UserDataEvent evt in sut.DeduplicateAsync(Source(), CancellationToken.None))
        {
            results.Add(evt);
        }

        results.Should().HaveCount(2);
    }

    [Fact]
    public async Task IsDuplicate_ConcurrentCallsWithTheSameEvent_OnlyOneReturnsFalse()
    {
        var sut = new UserDataEventDeduplicator();
        BalanceUpdateEvent evt = Event(1);

        var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => sut.IsDuplicate(evt))));

        results.Count(isDuplicate => !isDuplicate).Should().Be(1);
    }
}
