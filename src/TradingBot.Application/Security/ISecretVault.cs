namespace TradingBot.Application.Security;

/// <summary>
/// Port for encrypted-at-rest secret storage. The Infrastructure layer implements this against
/// Windows DPAPI (stage 04); the interface itself carries no assumption about the backing
/// mechanism, so a later stage could add a Windows Credential Manager or HSM-backed
/// implementation without touching any caller.
/// </summary>
public interface ISecretVault
{
    public Task StoreAsync(string key, ReadOnlyMemory<byte> plaintext, CancellationToken cancellationToken);

    /// <summary><see langword="null"/> if no secret is stored under <paramref name="key"/>.</summary>
    public Task<ReadOnlyMemory<byte>?> RetrieveAsync(string key, CancellationToken cancellationToken);

    /// <summary>No-op if no secret is stored under <paramref name="key"/>.</summary>
    public Task DeleteAsync(string key, CancellationToken cancellationToken);

    public Task<IReadOnlyList<string>> ListKeysAsync(CancellationToken cancellationToken);
}
