using System.Text;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Notifications;

public sealed class TelegramBotCredentialReaderTests
{
    [Fact]
    public async Task ReadAsync_WithTokenStored_ReturnsIt()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(TelegramBotCredentialReader.BotTokenVaultKey, Encoding.UTF8.GetBytes("bot-token"), CancellationToken.None);

        string? token = await TelegramBotCredentialReader.ReadAsync(vault, CancellationToken.None);

        token.Should().Be("bot-token");
    }

    [Fact]
    public async Task ReadAsync_WithNoTokenStored_ReturnsNullRatherThanThrowing()
    {
        var vault = new InMemorySecretVault();

        string? token = await TelegramBotCredentialReader.ReadAsync(vault, CancellationToken.None);

        token.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_WithBlankTokenStored_ReturnsNull()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(TelegramBotCredentialReader.BotTokenVaultKey, Encoding.UTF8.GetBytes("   "), CancellationToken.None);

        string? token = await TelegramBotCredentialReader.ReadAsync(vault, CancellationToken.None);

        token.Should().BeNull();
    }
}
