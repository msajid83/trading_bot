using System.Text;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

/// <summary>Only the configuration-gap paths are exercised here: a real SMTP send needs a live
/// server, which <see cref="SmtpEmailNotificationChannel"/> reaches directly via
/// <see cref="System.Net.Mail.SmtpClient"/> rather than through an injectable transport — the
/// same boundary <c>BinanceTestnetOrderGatewayClientTests</c> draws for real-network calls.</summary>
public sealed class SmtpEmailNotificationChannelTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert SampleAlert() => Alert.Create(AlertSeverity.Critical, AlertCategory.CircuitBreaker, "k1", "Title", "Message", At);

    private static EmailNotificationOptions EnabledOptions() => new()
    {
        Enabled = true, SmtpHost = "smtp.example.invalid", FromAddress = "bot@example.invalid", ToAddress = "operator@example.invalid",
    };

    private static async Task<InMemorySecretVault> VaultWithCredentialsAsync()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(SmtpCredentialReader.UsernameVaultKey, Encoding.UTF8.GetBytes("smtp-user"), CancellationToken.None);
        await vault.StoreAsync(SmtpCredentialReader.PasswordVaultKey, Encoding.UTF8.GetBytes("smtp-pass"), CancellationToken.None);
        return vault;
    }

    // ---- Boundary/failure: not configured ----

    [Fact]
    public async Task SendAsync_Disabled_ReturnsFailedWithoutAttemptingToSend()
    {
        var sut = new SmtpEmailNotificationChannel(await VaultWithCredentialsAsync(), EmailNotificationOptions.Disabled);

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_EnabledButNoSmtpHost_ReturnsFailedWithoutAttemptingToSend()
    {
        var sut = new SmtpEmailNotificationChannel(await VaultWithCredentialsAsync(), EnabledOptions() with { SmtpHost = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_EnabledButNoFromAddress_ReturnsFailedWithoutAttemptingToSend()
    {
        var sut = new SmtpEmailNotificationChannel(await VaultWithCredentialsAsync(), EnabledOptions() with { FromAddress = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_EnabledButNoToAddress_ReturnsFailedWithoutAttemptingToSend()
    {
        var sut = new SmtpEmailNotificationChannel(await VaultWithCredentialsAsync(), EnabledOptions() with { ToAddress = null });

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_EnabledButNoCredentialsInVault_ReturnsFailedWithoutAttemptingToSend()
    {
        var sut = new SmtpEmailNotificationChannel(new InMemorySecretVault(), EnabledOptions());

        NotificationSendResult result = await sut.SendAsync(SampleAlert(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("vault");
    }
}
