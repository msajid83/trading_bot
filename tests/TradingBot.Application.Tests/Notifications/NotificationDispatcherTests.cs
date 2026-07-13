using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Notifications;

public sealed class NotificationDispatcherTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert(string dedupeKey = "k1") =>
        Alert.Create(AlertSeverity.Warning, AlertCategory.Risk, dedupeKey, "Title", "Message", At);

    // ---- Normal ----

    [Fact]
    public async Task DispatchAsync_NotSuppressed_SendsToEveryChannel()
    {
        var channel1 = new FakeNotificationChannel("Channel1");
        var channel2 = new FakeNotificationChannel("Channel2");
        var sut = new NotificationDispatcher([channel1, channel2], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));

        AlertDispatchResult result = await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        result.Suppressed.Should().BeFalse();
        result.ChannelResults.Should().HaveCount(2);
        channel1.ReceivedAlerts.Should().ContainSingle();
        channel2.ReceivedAlerts.Should().ContainSingle();
    }

    [Fact]
    public async Task DispatchAsync_AlwaysRecordsIntoHistory()
    {
        var history = new AlertHistory();
        var sut = new NotificationDispatcher([], new AlertDeduplicator(), history, TimeSpan.FromMinutes(15));
        Alert alert = SampleAlert();

        await sut.DispatchAsync(alert, At, CancellationToken.None);

        history.GetRecent().Should().ContainSingle(a => a.Id == alert.Id);
    }

    // ---- Boundary/failure: suppression ----

    [Fact]
    public async Task DispatchAsync_SecondCallWithinSuppressWindow_IsSuppressedAndSkipsChannels()
    {
        var channel = new FakeNotificationChannel("Channel1");
        var sut = new NotificationDispatcher([channel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));
        await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        AlertDispatchResult result = await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        result.Suppressed.Should().BeTrue();
        result.ChannelResults.Should().BeEmpty();
        channel.ReceivedAlerts.Should().ContainSingle("only the first, non-suppressed alert should have reached the channel");
    }

    [Fact]
    public async Task DispatchAsync_SuppressedAlert_IsStillRecordedInHistory()
    {
        var history = new AlertHistory();
        var sut = new NotificationDispatcher([], new AlertDeduplicator(), history, TimeSpan.FromMinutes(15));
        await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        history.GetRecent().Should().HaveCount(2, "history must reflect every alert raised, suppressed or not");
    }

    // ---- Failure: one channel fails ----

    [Fact]
    public async Task DispatchAsync_OneChannelThrows_StillAttemptsTheRest()
    {
        var failingChannel = new FakeNotificationChannel("Failing") { ExceptionToThrow = new InvalidOperationException("boom") };
        var okChannel = new FakeNotificationChannel("Ok");
        var sut = new NotificationDispatcher([failingChannel, okChannel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));

        AlertDispatchResult result = await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        result.ChannelResults.Should().Contain(r => r.ChannelName == "Failing" && !r.Result.Success);
        result.ChannelResults.Should().Contain(r => r.ChannelName == "Ok" && r.Result.Success);
    }

    [Fact]
    public async Task DispatchAsync_OneChannelReturnsFailure_StillReportsTheOthersSucceeding()
    {
        var failingChannel = new FakeNotificationChannel("Failing") { ResultToReturn = NotificationSendResult.Failed("not configured") };
        var okChannel = new FakeNotificationChannel("Ok");
        var sut = new NotificationDispatcher([failingChannel, okChannel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));

        AlertDispatchResult result = await sut.DispatchAsync(SampleAlert(), At, CancellationToken.None);

        result.ChannelResults.Should().Contain(r => r.ChannelName == "Failing" && r.Result.ErrorMessage == "not configured");
        result.ChannelResults.Should().Contain(r => r.ChannelName == "Ok" && r.Result.Success);
    }

    // ---- Failure ----

    [Fact]
    public async Task DispatchAsync_NullAlert_Throws()
    {
        var sut = new NotificationDispatcher([], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));

        Func<Task> act = () => sut.DispatchAsync(null!, At, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public async Task DispatchAsync_ManyParallelDistinctKeys_AllReachEveryChannel()
    {
        var channel = new FakeNotificationChannel("Channel1");
        var sut = new NotificationDispatcher([channel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => sut.DispatchAsync(SampleAlert($"k{i}"), At, CancellationToken.None)));

        channel.ReceivedAlerts.Should().HaveCount(20);
    }
}
