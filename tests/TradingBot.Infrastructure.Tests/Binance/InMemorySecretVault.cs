using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>In-memory <see cref="ISecretVault"/> test double — the real DPAPI-backed
/// implementation is exercised in <c>Security/DpapiSecretVaultTests.cs</c>; this stage's tests
/// only need something that supplies credential bytes deterministically.</summary>
internal sealed class InMemorySecretVault : ISecretVault
{
    private readonly Dictionary<string, byte[]> _store = [];

    public Task StoreAsync(string key, ReadOnlyMemory<byte> plaintext, CancellationToken cancellationToken)
    {
        _store[key] = plaintext.ToArray();
        return Task.CompletedTask;
    }

    public Task<ReadOnlyMemory<byte>?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        if (_store.TryGetValue(key, out byte[]? value))
        {
            return Task.FromResult<ReadOnlyMemory<byte>?>(value);
        }

        return Task.FromResult<ReadOnlyMemory<byte>?>(null);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        _store.Remove(key);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListKeysAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([.. _store.Keys]);
}
