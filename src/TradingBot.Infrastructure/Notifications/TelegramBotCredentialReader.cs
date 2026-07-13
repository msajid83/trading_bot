using System.Text;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>The vault-key naming convention for the Telegram bot token, mirroring
/// <c>Binance.BinanceApiCredentialReader</c>'s shape. An operator populates this key via the
/// existing <c>CredentialVaultService.StoreCredentialAsync</c> — this stage adds no new storage
/// UI/API, only the read side <see cref="TelegramNotificationChannel"/> needs.</summary>
internal static class TelegramBotCredentialReader
{
    public const string BotTokenVaultKey = "TelegramBotToken";

    /// <summary><see langword="null"/> if no token is stored — the caller decides how to report
    /// "not configured" rather than this reader throwing, since a notification channel must
    /// never let configuration gaps become an unhandled exception.</summary>
    public static async Task<string?> ReadAsync(ISecretVault secretVault, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte>? tokenBytes = await secretVault.RetrieveAsync(BotTokenVaultKey, cancellationToken).ConfigureAwait(false);

        if (tokenBytes is not { } bytes)
        {
            return null;
        }

        string token = Encoding.UTF8.GetString(bytes.Span);
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }
}
