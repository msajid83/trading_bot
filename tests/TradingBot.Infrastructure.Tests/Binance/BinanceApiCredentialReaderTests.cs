using System.Text;
using TradingBot.Application.Account;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class BinanceApiCredentialReaderTests
{
    [Fact]
    public async Task ReadAsync_WithBothKeysStored_ReturnsThem()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(BinanceApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("my-api-key"), CancellationToken.None);
        await vault.StoreAsync(BinanceApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("my-api-secret"), CancellationToken.None);

        (string apiKey, string apiSecret) = await BinanceApiCredentialReader.ReadAsync(vault, CancellationToken.None);

        apiKey.Should().Be("my-api-key");
        apiSecret.Should().Be("my-api-secret");
    }

    [Fact]
    public async Task ReadAsync_WithNeitherKeyStored_Throws()
    {
        var vault = new InMemorySecretVault();

        Func<Task> act = () => BinanceApiCredentialReader.ReadAsync(vault, CancellationToken.None);

        await act.Should().ThrowAsync<AccountCredentialsNotConfiguredException>();
    }

    [Fact]
    public async Task ReadAsync_WithOnlyApiKeyStored_Throws()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(BinanceApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("my-api-key"), CancellationToken.None);

        Func<Task> act = () => BinanceApiCredentialReader.ReadAsync(vault, CancellationToken.None);

        await act.Should().ThrowAsync<AccountCredentialsNotConfiguredException>();
    }

    [Fact]
    public async Task ReadAsync_WithOnlyApiSecretStored_Throws()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(BinanceApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("my-api-secret"), CancellationToken.None);

        Func<Task> act = () => BinanceApiCredentialReader.ReadAsync(vault, CancellationToken.None);

        await act.Should().ThrowAsync<AccountCredentialsNotConfiguredException>();
    }

    [Fact]
    public async Task ReadAsync_WithBlankApiKeyStored_Throws()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(BinanceApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("   "), CancellationToken.None);
        await vault.StoreAsync(BinanceApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("my-api-secret"), CancellationToken.None);

        Func<Task> act = () => BinanceApiCredentialReader.ReadAsync(vault, CancellationToken.None);

        await act.Should().ThrowAsync<AccountCredentialsNotConfiguredException>();
    }
}
