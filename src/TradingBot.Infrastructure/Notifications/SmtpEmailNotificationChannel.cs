using System.Net;
using System.Net.Mail;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Domain.Alerts;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>
/// Sends an <see cref="Alert"/> via SMTP using the BCL's <see cref="SmtpClient"/> — no
/// third-party mail package dependency, consistent with this codebase's preference for the
/// standard library over a new NuGet reference where it is genuinely sufficient.
/// </summary>
public sealed class SmtpEmailNotificationChannel(ISecretVault secretVault, EmailNotificationOptions options) : INotificationChannel
{
    public string ChannelName => "Email";

    public async Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        if (!options.Enabled || string.IsNullOrWhiteSpace(options.SmtpHost) || string.IsNullOrWhiteSpace(options.FromAddress)
            || string.IsNullOrWhiteSpace(options.ToAddress))
        {
            return NotificationSendResult.Failed("Email notifications are not configured.");
        }

        (string Username, string Password)? credentials = await SmtpCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        if (credentials is not { } creds)
        {
            return NotificationSendResult.Failed("SMTP credentials are not configured in the secret vault.");
        }

        using var client = new SmtpClient(options.SmtpHost, options.SmtpPort)
        {
            EnableSsl = options.UseSsl,
            Credentials = new NetworkCredential(creds.Username, creds.Password),
            Timeout = (int)options.Timeout.TotalMilliseconds,
        };

        using var message = new MailMessage(options.FromAddress, options.ToAddress)
        {
            Subject = $"[{alert.Severity}] {alert.Title}",
            Body = alert.Message,
        };

        try
        {
            await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
            return NotificationSendResult.Ok();
        }
        catch (SmtpException ex)
        {
            return NotificationSendResult.Failed($"SMTP send failed: {ex.Message}");
        }
    }
}
