using System.Text;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Notifications;

/// <summary>The vault-key naming convention for the SMTP username/password pair, mirroring
/// <c>Binance.BinanceApiCredentialReader</c>'s shape.</summary>
internal static class SmtpCredentialReader
{
    public const string UsernameVaultKey = "SmtpUsername";
    public const string PasswordVaultKey = "SmtpPassword";

    /// <summary><see langword="null"/> if either key is missing — the caller decides how to
    /// report "not configured" rather than this reader throwing.</summary>
    public static async Task<(string Username, string Password)?> ReadAsync(ISecretVault secretVault, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte>? usernameBytes = await secretVault.RetrieveAsync(UsernameVaultKey, cancellationToken).ConfigureAwait(false);
        ReadOnlyMemory<byte>? passwordBytes = await secretVault.RetrieveAsync(PasswordVaultKey, cancellationToken).ConfigureAwait(false);

        if (usernameBytes is not { } userBytes || passwordBytes is not { } passBytes)
        {
            return null;
        }

        string username = Encoding.UTF8.GetString(userBytes.Span);
        string password = Encoding.UTF8.GetString(passBytes.Span);

        return string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) ? null : (username, password);
    }
}
