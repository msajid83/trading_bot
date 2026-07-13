using System.Net;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

public sealed class WhatsAppWebhookNotificationChannelTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert() => Alert.Create(AlertSeverity.Info, AlertCategory.System, "k1", "Title", "Message", At);

    private static WhatsAppNotificationOptions EnabledOptions() =>
        new() { Enabled = true, Url = new Uri("https://example.invalid/whatsapp"), Timeout = TimeSpan.FromSeconds(5) };

    // ---- Normal ----

    [Fact]
    public async Task SendAsync_EnabledAndReachable_ReturnsOk()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WhatsAppWebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeTrue();
    }

    // ---- Boundary/failure: disabled by default ----

    [Fact]
    public async Task SendAsync_DefaultDisabledOptions_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WhatsAppWebhookNotificationChannel(new HttpClient(handler), WhatsAppNotificationOptions.Disabled);

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_EnabledButNoUrl_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new WhatsAppWebhookNotificationChannel(new HttpClient(handler), new WhatsAppNotificationOptions { Enabled = true, Url = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    // ---- Failure: transport ----

    [Fact]
    public async Task SendAsync_NonSuccessStatusCode_ReturnsFailedWithStatusInMessage()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.BadRequest));
        var sut = new WhatsAppWebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("400");
    }

    [Fact]
    public async Task SendAsync_HttpRequestException_ReturnsFailedRatherThanThrowing()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("connection reset"));
        var sut = new WhatsAppWebhookNotificationChannel(new HttpClient(handler), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("connection reset");
    }
}
