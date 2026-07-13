using System.Net.Http.Json;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>
/// The objective's "optional WhatsApp adapter" — a generic HTTPS POST to an operator-configured
/// WhatsApp Business API-compatible endpoint (Meta Cloud API, Twilio, or any provider exposing a
/// webhook-shaped API), disabled by default (<see cref="WhatsAppNotificationOptions.Enabled"/>).
/// Not wired into <c>NotificationDispatcher</c> unless an operator explicitly enables it — no
/// hidden default that starts sending WhatsApp messages nobody configured.
/// </summary>
public sealed class WhatsAppWebhookNotificationChannel(HttpClient httpClient, WhatsAppNotificationOptions options) : INotificationChannel
{
    public string ChannelName => "WhatsApp";

    public async Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        if (!options.Enabled || options.Url is null)
        {
            return NotificationSendResult.Failed("WhatsApp notifications are not configured.");
        }

        var payload = new
        {
            severity = alert.Severity.ToString(),
            category = alert.Category.ToString(),
            title = alert.Title,
            message = alert.Message,
            occurredAtUtc = alert.OccurredAtUtc.Value,
        };

        using var timeoutSource = new CancellationTokenSource(options.Timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            using HttpResponseMessage response = await httpClient
                .PostAsJsonAsync(options.Url, payload, linkedSource.Token)
                .ConfigureAwait(false);

            return response.IsSuccessStatusCode
                ? NotificationSendResult.Ok()
                : NotificationSendResult.Failed($"WhatsApp endpoint returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }
        catch (HttpRequestException ex)
        {
            return NotificationSendResult.Failed($"WhatsApp request failed: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NotificationSendResult.Failed($"WhatsApp request timed out after {options.Timeout}.");
        }
    }
}
