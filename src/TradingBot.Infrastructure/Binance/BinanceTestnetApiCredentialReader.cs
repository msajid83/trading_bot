using System.Text;
using TradingBot.Application.Account;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// The vault-key naming convention for the Binance Spot <b>Testnet</b> API key/secret pair —
/// deliberately separate vault keys from <see cref="BinanceApiCredentialReader"/>'s mainnet ones,
/// since a Testnet account's credentials are issued independently by
/// <c>https://testnet.binance.vision</c> and must never be confused with, or accidentally
/// substituted for, production credentials. An operator populates these via the existing stage 04
/// <c>CredentialVaultService.StoreCredentialAsync</c>, exactly as the mainnet reader documents.
/// </summary>
internal static class BinanceTestnetApiCredentialReader
{
    public const string ApiKeyVaultKey = "BinanceTestnetApiKey";
    public const string ApiSecretVaultKey = "BinanceTestnetApiSecret";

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
