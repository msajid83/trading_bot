using System.Text;
using TradingBot.Application.Security;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

public sealed class CredentialVaultServiceTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);

    [Fact]
    public async Task StoreCredentialAsync_ThenRetrieve_RoundTrips()
    {
        var vault = new InMemorySecretVault();
        var sut = new CredentialVaultService(vault);
        byte[] secretBytes = Encoding.UTF8.GetBytes("super-secret-api-key");

        await sut.StoreCredentialAsync(
            Owner, "binance-spot", "Binance Spot API Key", [DeclaredApiPermission.Read, DeclaredApiPermission.SpotTrade],
            secretBytes, Now(), CancellationToken.None);

        ReadOnlyMemory<byte>? retrieved = await sut.RetrieveCredentialAsync("binance-spot", CancellationToken.None);
        retrieved!.Value.ToArray().Should().BeEquivalentTo(secretBytes);
    }

    [Fact]
    public async Task StoreCredentialAsync_DeclaringWithdraw_ThrowsAndNeverTouchesVault()
    {
        var vault = new InMemorySecretVault();
        var sut = new CredentialVaultService(vault);

        Func<Task> act = () => sut.StoreCredentialAsync(
            Owner, "binance-spot", "Binance Spot API Key", [DeclaredApiPermission.Withdraw],
            "secret"u8.ToArray(), Now(), CancellationToken.None);

        await act.Should().ThrowAsync<WithdrawalPermissionProhibitedException>();
        (await vault.ListKeysAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task StoreCredentialAsync_RecordsAuditEntryWithoutSecretValue()
    {
        var vault = new InMemorySecretVault();
        var sut = new CredentialVaultService(vault);

        await sut.StoreCredentialAsync(
            Owner, "binance-spot", "Binance Spot API Key", [DeclaredApiPermission.Read],
            "secret-value"u8.ToArray(), Now(), CancellationToken.None);

        sut.History.Should().ContainSingle();
        sut.History[0].Action.Should().Be(SecretAuditAction.Stored);
        sut.History[0].Key.Should().Be("binance-spot");
    }

    [Fact]
    public async Task DeleteCredentialAsync_RemovesFromVaultAndDescriptors()
    {
        var vault = new InMemorySecretVault();
        var sut = new CredentialVaultService(vault);
        await sut.StoreCredentialAsync(
            Owner, "key1", "purpose", [DeclaredApiPermission.Read], "value"u8.ToArray(), Now(), CancellationToken.None);

        await sut.DeleteCredentialAsync(Owner, "key1", Now(), CancellationToken.None);

        sut.Descriptors.Should().BeEmpty();
        (await sut.RetrieveCredentialAsync("key1", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task History_IsAppendOnlyAcrossStoreAndDelete()
    {
        var vault = new InMemorySecretVault();
        var sut = new CredentialVaultService(vault);

        await sut.StoreCredentialAsync(
            Owner, "key1", "purpose", [DeclaredApiPermission.Read], "value"u8.ToArray(), Now(), CancellationToken.None);
        await sut.DeleteCredentialAsync(Owner, "key1", Now(), CancellationToken.None);

        sut.History.Should().HaveCount(2);
        sut.History[0].Action.Should().Be(SecretAuditAction.Stored);
        sut.History[1].Action.Should().Be(SecretAuditAction.Deleted);
    }
}
