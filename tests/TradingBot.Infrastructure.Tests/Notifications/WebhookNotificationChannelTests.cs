using System.Net;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

public sealed class WebhookNotificationChannelTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert() => Alert.Create(AlertSeverity.Critical, AlertCategory.TradeControl, "k1", "Title", "Message", At);

    private static WebhookNotificationOptions EnabledOptions() =>
        new() { Enabled = true, Url = new Uri("https://example.invalid/webhook"), Timeout = TimeSpan.FromSeconds(5) };

    // ---- Normal ----

    [Fact]
    public async Task SendAsync_EnabledAndReachable_ReturnsOk()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeTrue();
    }

    // ---- Boundary/failure: not configured ----

    [Fact]
    public async Task SendAsync_Disabled_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WebhookNotificationChannel(new HttpClient(handler), WebhookNotificationOptions.Disabled);

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_EnabledButNoUrl_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WebhookNotificationChannel(new HttpClient(handler), new WebhookNotificationOptions { Enabled = true, Url = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    // ---- Failure: transport ----

    [Fact]
    public async Task SendAsync_NonSuccessStatusCode_ReturnsFailedWithStatusInMessage()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var sut = new WebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("500");
    }

    [Fact]
    public async Task SendAsync_HttpRequestException_ReturnsFailedRatherThanThrowing()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("connection refused"));
        var sut = new WebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("connection refused");
    }

    [Fact]
    public async Task SendAsync_TimesOut_ReturnsFailedRatherThanThrowing()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new TaskCanceledException());
        var sut = new WebhookNotificationChannel(
            new HttpClient(handler), EnabledOptions() with { Timeout = TimeSpan.FromMilliseconds(1) });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
    }
}
