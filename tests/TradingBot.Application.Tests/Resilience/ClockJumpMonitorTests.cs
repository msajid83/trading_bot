using TradingBot.Application.Diagnostics;
using TradingBot.Application.Notifications;
using TradingBot.Application.Tests.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Resilience;

public sealed class ClockJumpMonitorTests
{
    private static readonly Instant Baseline = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Instant Plus(Instant instant, TimeSpan offset) => Instant.FromUtc(instant.Value + offset);

    private static (ClockJumpMonitor Sut, FakeNotificationChannel Channel) BuildSut(TimeSpan maxForwardJump)
    {
        var channel = new FakeNotificationChannel("Test");
        var dispatcher = new NotificationDispatcher([channel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));
        var sut = new ClockJumpMonitor(new ClockJumpDetector(maxForwardJump), dispatcher);
        return (sut, channel);
    }

    // ---- Normal ----

    [Fact]
    public async Task CheckAsync_NormalCadence_RaisesNoAlert()
    {
        (ClockJumpMonitor sut, FakeNotificationChannel channel) = BuildSut(TimeSpan.FromMinutes(5));
        await sut.CheckAsync(Baseline, CancellationToken.None);

        ClockJumpFinding? finding = await sut.CheckAsync(Plus(Baseline, TimeSpan.FromSeconds(1)), CancellationToken.None);

        finding.Should().BeNull();
        channel.ReceivedAlerts.Should().BeEmpty();
    }

    // ---- Failure: jump detected ----

    [Fact]
    public async Task CheckAsync_BackwardJump_RaisesACriticalAlert()
    {
        (ClockJumpMonitor sut, FakeNotificationChannel channel) = BuildSut(TimeSpan.FromMinutes(5));
        await sut.CheckAsync(Baseline, CancellationToken.None);

        ClockJumpFinding? finding = await sut.CheckAsync(Plus(Baseline, TimeSpan.FromMinutes(-10)), CancellationToken.None);

        finding.Should().NotBeNull();
        channel.ReceivedAlerts.Should().ContainSingle();
        channel.ReceivedAlerts[0].Severity.Should().Be(AlertSeverity.Critical);
        channel.ReceivedAlerts[0].Category.Should().Be(AlertCategory.System);
    }

    [Fact]
    public async Task CheckAsync_LargeForwardJump_RaisesACriticalAlert()
    {
        (ClockJumpMonitor sut, FakeNotificationChannel channel) = BuildSut(TimeSpan.FromMinutes(5));
        await sut.CheckAsync(Baseline, CancellationToken.None);

        await sut.CheckAsync(Plus(Baseline, TimeSpan.FromHours(1)), CancellationToken.None);

        channel.ReceivedAlerts.Should().ContainSingle();
    }

    // ---- Recovery: repeated jumps within the dedup window only alert once ----

    [Fact]
    public async Task CheckAsync_RepeatedJumpsWithinTheSuppressWindow_OnlyAlertsOnce()
    {
        (ClockJumpMonitor sut, FakeNotificationChannel channel) = BuildSut(TimeSpan.Zero);
        await sut.CheckAsync(Baseline, CancellationToken.None);

        // Every subsequent call is >0 delta forward against a zero-tolerance detector, so every
        // call after the first reports a finding — but the alert dispatcher's own dedup window
        // (15 minutes, matching production wiring) should still collapse them to one alert.
        await sut.CheckAsync(Plus(Baseline, TimeSpan.FromSeconds(1)), CancellationToken.None);
        await sut.CheckAsync(Plus(Baseline, TimeSpan.FromSeconds(2)), CancellationToken.None);

        channel.ReceivedAlerts.Should().ContainSingle("the alert dedupe window collapses repeated clock-jump alerts into one notification");
    }
}
