using System.Text;
using TradingBot.Infrastructure.Security;

namespace TradingBot.Infrastructure.Tests.Security;

/// <summary>
/// Integration tests against the real Windows DPAPI subsystem (docs_governance/06_Test_Strategy.md:
/// "integration" tests). Each test uses its own isolated temp directory so no test depends on,
/// or pollutes, another's vault state or the real user profile's secret store.
/// </summary>
public sealed class DpapiSecretVaultTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "TradingBotVaultTests_" + Guid.NewGuid().ToString("N"));

    private DpapiSecretVault CreateVault() => new(new SecretVaultOptions { RootDirectory = _tempRoot });

    [Fact]
    public async Task StoreAsync_ThenRetrieveAsync_RoundTripsPlaintext()
    {
        DpapiSecretVault vault = CreateVault();
        byte[] plaintext = Encoding.UTF8.GetBytes("super-secret-value");

        await vault.StoreAsync("test-key", plaintext, CancellationToken.None);
        ReadOnlyMemory<byte>? retrieved = await vault.RetrieveAsync("test-key", CancellationToken.None);

        retrieved.Should().NotBeNull();
        retrieved!.Value.ToArray().Should().BeEquivalentTo(plaintext);
    }

    [Fact]
    public async Task RetrieveAsync_UnknownKey_ReturnsNull()
    {
        DpapiSecretVault vault = CreateVault();

        ReadOnlyMemory<byte>? retrieved = await vault.RetrieveAsync("does-not-exist", CancellationToken.None);

        retrieved.Should().BeNull();
    }

    [Fact]
    public async Task StoredFile_NeverContainsThePlaintextBytes()
    {
        // The whole point of DPAPI: what lands on disk must not be the plaintext, byte for byte.
        DpapiSecretVault vault = CreateVault();
        byte[] plaintext = Encoding.UTF8.GetBytes("super-secret-value-that-must-not-appear-on-disk");

        await vault.StoreAsync("test-key", plaintext, CancellationToken.None);

        byte[] rawFileBytes = await File.ReadAllBytesAsync(Path.Combine(_tempRoot, "test-key.secret"));
        string rawFileAsLatin1 = Encoding.Latin1.GetString(rawFileBytes);
        rawFileAsLatin1.Should().NotContain("super-secret-value-that-must-not-appear-on-disk");
    }

    [Fact]
    public async Task DeleteAsync_RemovesTheSecret()
    {
        DpapiSecretVault vault = CreateVault();
        await vault.StoreAsync("test-key", "value"u8.ToArray(), CancellationToken.None);

        await vault.DeleteAsync("test-key", CancellationToken.None);

        (await vault.RetrieveAsync("test-key", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_UnknownKey_IsANoOp()
    {
        DpapiSecretVault vault = CreateVault();

        Func<Task> act = () => vault.DeleteAsync("never-stored", CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ListKeysAsync_ReturnsAllStoredKeys()
    {
        DpapiSecretVault vault = CreateVault();
        await vault.StoreAsync("key-a", "1"u8.ToArray(), CancellationToken.None);
        await vault.StoreAsync("key-b", "2"u8.ToArray(), CancellationToken.None);

        IReadOnlyList<string> keys = await vault.ListKeysAsync(CancellationToken.None);

        keys.Should().BeEquivalentTo(["key-a", "key-b"]);
    }

    [Fact]
    public async Task ListKeysAsync_WhenVaultDirectoryDoesNotExistYet_ReturnsEmpty()
    {
        DpapiSecretVault vault = CreateVault();

        IReadOnlyList<string> keys = await vault.ListKeysAsync(CancellationToken.None);

        keys.Should().BeEmpty();
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("..\\escape")]
    [InlineData("a/b")]
    [InlineData("")]
    [InlineData(" ")]
    public async Task StoreAsync_WithPathTraversalOrInvalidKey_Throws(string maliciousKey)
    {
        DpapiSecretVault vault = CreateVault();

        Func<Task> act = () => vault.StoreAsync(maliciousKey, "x"u8.ToArray(), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task StoreAsync_WithKeyExceedingMaxLength_Throws()
    {
        DpapiSecretVault vault = CreateVault();
        string tooLong = new('a', 101);

        Func<Task> act = () => vault.StoreAsync(tooLong, "x"u8.ToArray(), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ConcurrentStoresToDifferentKeys_AllSucceedAndRoundTrip()
    {
        DpapiSecretVault vault = CreateVault();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
            vault.StoreAsync($"key-{i}", Encoding.UTF8.GetBytes($"value-{i}"), CancellationToken.None)));

        IReadOnlyList<string> keys = await vault.ListKeysAsync(CancellationToken.None);
        keys.Should().HaveCount(20);

        for (int i = 0; i < 20; i++)
        {
            ReadOnlyMemory<byte>? value = await vault.RetrieveAsync($"key-{i}", CancellationToken.None);
            Encoding.UTF8.GetString(value!.Value.Span).Should().Be($"value-{i}");
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
