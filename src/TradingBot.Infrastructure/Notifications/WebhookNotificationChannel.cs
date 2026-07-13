using System.Net.Http.Json;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>Posts an <see cref="Alert"/> as a JSON payload to a configured URL — the generic
/// adapter any receiving system (Slack incoming webhook, PagerDuty, a custom endpoint, ...) can
/// consume without this codebase needing to know which one.</summary>
public sealed class WebhookNotificationChannel(HttpClient httpClient, WebhookNotificationOptions options) : INotificationChannel
{
    public string ChannelName => "Webhook";

    public async Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        if (!options.Enabled || options.Url is null)
        {
            return NotificationSendResult.Failed("Webhook notifications are not configured.");
        }

        var payload = new
        {
            id = alert.Id.Value,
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
                : NotificationSendResult.Failed($"Webhook returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }
        catch (HttpRequestException ex)
        {
            return NotificationSendResult.Failed($"Webhook request failed: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NotificationSendResult.Failed($"Webhook request timed out after {options.Timeout}.");
        }
    }
}
