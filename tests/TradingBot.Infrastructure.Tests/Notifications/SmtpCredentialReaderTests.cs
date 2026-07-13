using System.Text;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

public sealed class SmtpCredentialReaderTests
{
    [Fact]
    public async Task ReadAsync_WithBothStored_ReturnsThem()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(SmtpCredentialReader.UsernameVaultKey, Encoding.UTF8.GetBytes("smtp-user"), CancellationToken.None);
        await vault.StoreAsync(SmtpCredentialReader.PasswordVaultKey, Encoding.UTF8.GetBytes("smtp-pass"), CancellationToken.None);

        (string Username, string Password)? credentials = await SmtpCredentialReader.ReadAsync(vault, CancellationToken.None);

        credentials.Should().Be(("smtp-user", "smtp-pass"));
    }

    [Fact]
    public async Task ReadAsync_WithNeitherStored_ReturnsNullRatherThanThrowing()
    {
        var vault = new InMemorySecretVault();

        (string Username, string Password)? credentials = await SmtpCredentialReader.ReadAsync(vault, CancellationToken.None);

        credentials.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_WithOnlyUsernameStored_ReturnsNull()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(SmtpCredentialReader.UsernameVaultKey, Encoding.UTF8.GetBytes("smtp-user"), CancellationToken.None);

        (string Username, string Password)? credentials = await SmtpCredentialReader.ReadAsync(vault, CancellationToken.None);

        credentials.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_WithBlankPasswordStored_ReturnsNull()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(SmtpCredentialReader.UsernameVaultKey, Encoding.UTF8.GetBytes("smtp-user"), CancellationToken.None);
        await vault.StoreAsync(SmtpCredentialReader.PasswordVaultKey, Encoding.UTF8.GetBytes("   "), CancellationToken.None);

        (string Username, string Password)? credentials = await SmtpCredentialReader.ReadAsync(vault, CancellationToken.None);

        credentials.Should().BeNull();
    }
}
