using System.Text;
using TradingBot.Application.Account;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// The vault-key naming convention for the Binance API key/secret pair, and the shared logic to
/// read both and decode them from the vault's opaque bytes. An operator populates these two keys
/// via the existing stage 04 <c>CredentialVaultService.StoreCredentialAsync</c> — this stage adds
/// no new storage UI/API, only the read side signed requests need.
/// </summary>
internal static class BinanceApiCredentialReader
{
    public const string ApiKeyVaultKey = "BinanceApiKey";
    public const string ApiSecretVaultKey = "BinanceApiSecret";

    public static async Task<(string ApiKey, string ApiSecret)> ReadAsync(ISecretVault secretVault, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte>? apiKeyBytes = await secretVault.RetrieveAsync(ApiKeyVaultKey, cancellationToken).ConfigureAwait(false);
        ReadOnlyMemory<byte>? apiSecretBytes = await secretVault.RetrieveAsync(ApiSecretVaultKey, cancellationToken).ConfigureAwait(false);

        if (apiKeyBytes is not { } keyBytes || apiSecretBytes is not { } secretBytes)
        {
            throw new AccountCredentialsNotConfiguredException();
        }

        string apiKey = Encoding.UTF8.GetString(keyBytes.Span);
        string apiSecret = Encoding.UTF8.GetString(secretBytes.Span);

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new AccountCredentialsNotConfiguredException();
        }

        return (apiKey, apiSecret);
    }
}
