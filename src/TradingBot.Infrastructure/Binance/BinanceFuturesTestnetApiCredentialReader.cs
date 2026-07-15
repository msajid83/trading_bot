using System.Text;
using TradingBot.Application.Account;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// The vault-key naming convention for the Binance USDS-M Futures <b>Testnet</b> API key/secret
/// pair — deliberately separate vault keys from both <see cref="BinanceApiCredentialReader"/>
/// (mainnet spot) and <see cref="BinanceTestnetApiCredentialReader"/> (Spot Testnet), since
/// Binance issues Futures Testnet credentials independently from
/// <c>https://testnet.binancefuture.com</c> and they must never be confused with, or accidentally
/// substituted for, either spot credential pair. An operator populates these via the existing
/// stage 04 <c>CredentialVaultService.StoreCredentialAsync</c>.
/// </summary>
internal static class BinanceFuturesTestnetApiCredentialReader
{
    public const string ApiKeyVaultKey = "BinanceFuturesTestnetApiKey";
    public const string ApiSecretVaultKey = "BinanceFuturesTestnetApiSecret";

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
