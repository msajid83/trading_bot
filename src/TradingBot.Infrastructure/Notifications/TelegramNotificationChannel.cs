using System.Net.Http.Json;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Domain.Alerts;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>Sends an <see cref="Alert"/> via the Telegram Bot API's <c>sendMessage</c> endpoint —
/// a plain HTTPS POST, no SDK dependency needed.</summary>
public sealed class TelegramNotificationChannel(HttpClient httpClient, ISecretVault secretVault, TelegramNotificationOptions options)
    : INotificationChannel
{
    public string ChannelName => "Telegram";

    public async Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        if (!options.Enabled || string.IsNullOrWhiteSpace(options.ChatId))
        {
            return NotificationSendResult.Failed("Telegram notifications are not configured.");
        }

        string? botToken = await TelegramBotCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        if (botToken is null)
        {
            return NotificationSendResult.Failed("Telegram bot token is not configured in the secret vault.");
        }

        var payload = new
        {
            chat_id = options.ChatId,
            text = $"[{alert.Severity}] {alert.Title}\n{alert.Message}",
        };

        using var timeoutSource = new CancellationTokenSource(options.Timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            var requestUri = new Uri($"https://api.telegram.org/bot{botToken}/sendMessage");
            using HttpResponseMessage response = await httpClient
                .PostAsJsonAsync(requestUri, payload, linkedSource.Token)
                .ConfigureAwait(false);

            return response.IsSuccessStatusCode
                ? NotificationSendResult.Ok()
                : NotificationSendResult.Failed($"Telegram API returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }
        catch (HttpRequestException ex)
        {
            return NotificationSendResult.Failed($"Telegram request failed: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NotificationSendResult.Failed($"Telegram request timed out after {options.Timeout}.");
        }
    }
}
