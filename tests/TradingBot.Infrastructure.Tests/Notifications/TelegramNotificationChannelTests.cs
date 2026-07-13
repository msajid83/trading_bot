using System.Net;
using System.Text;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

public sealed class TelegramNotificationChannelTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert() => Alert.Create(AlertSeverity.Warning, AlertCategory.Risk, "k1", "Title", "Message", At);

    private static TelegramNotificationOptions EnabledOptions() => new() { Enabled = true, ChatId = "12345", Timeout = TimeSpan.FromSeconds(5) };

    private static async Task<InMemorySecretVault> VaultWithTokenAsync()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(TelegramBotCredentialReader.BotTokenVaultKey, Encoding.UTF8.GetBytes("bot-token"), CancellationToken.None);
        return vault;
    }

    // ---- Normal ----

    [Fact]
    public async Task SendAsync_EnabledConfiguredAndReachable_ReturnsOk()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new TelegramNotificationChannel(new HttpClient(handler), await VaultWithTokenAsync(), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeTrue();
    }

    // ---- Boundary/failure: not configured ----

    [Fact]
    public async Task SendAsync_Disabled_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new TelegramNotificationChannel(new HttpClient(handler), await VaultWithTokenAsync(), TelegramNotificationOptions.Disabled);

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_EnabledButNoChatId_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new TelegramNotificationChannel(
            new HttpClient(handler), await VaultWithTokenAsync(), new TelegramNotificationOptions { Enabled = true, ChatId = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_EnabledButNoBotTokenInVault_ReturnsFailedWithoutMakingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new TelegramNotificationChannel(new HttpClient(handler), new InMemorySecretVault(), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("vault");
        handler.CallCount.Should().Be(0);
    }

    // ---- Failure: transport ----

    [Fact]
    public async Task SendAsync_NonSuccessStatusCode_ReturnsFailedWithStatusInMessage()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var sut = new TelegramNotificationChannel(new HttpClient(handler), await VaultWithTokenAsync(), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("401");
    }

    [Fact]
    public async Task SendAsync_HttpRequestException_ReturnsFailedRatherThanThrowing()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("dns failure"));
        var sut = new TelegramNotificationChannel(new HttpClient(handler), await VaultWithTokenAsync(), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("dns failure");
    }
}
