using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Notifications;

public sealed class AlertHistoryTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert(string dedupeKey) => Alert.Create(AlertSeverity.Info, AlertCategory.System, dedupeKey, "Title", "Message", At);

    // ---- Normal ----

    [Fact]
    public void GetRecent_AfterRecordingSeveral_ReturnsThemInOrder()
    {
        var sut = new AlertHistory();
        Alert first = SampleAlert("k1");
        Alert second = SampleAlert("k2");

        sut.Record(first);
        sut.Record(second);

        sut.GetRecent().Should().Equal(first, second);
    }

    // ---- Boundary ----

    [Fact]
    public void Record_BeyondCapacity_DropsTheOldestEntry()
    {
        var sut = new AlertHistory(capacity: 2);
        Alert first = SampleAlert("k1");
        Alert second = SampleAlert("k2");
        Alert third = SampleAlert("k3");

        sut.Record(first);
        sut.Record(second);
        sut.Record(third);

        sut.GetRecent().Should().Equal(second, third);
    }

    // ---- Concurrency ----

    [Fact]
    public void Record_ManyParallelCalls_NeverExceedsCapacity()
    {
        var sut = new AlertHistory(capacity: 10);

        Parallel.For(0, 100, i => sut.Record(SampleAlert($"k{i}")));

        sut.GetRecent().Should().HaveCount(10);
    }
}
