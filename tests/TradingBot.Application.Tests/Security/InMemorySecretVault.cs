using TradingBot.Application.Security;

namespace TradingBot.Application.Tests.Security;

/// <summary>In-memory <see cref="ISecretVault"/> test double — the real DPAPI-backed
/// implementation is exercised in TradingBot.Infrastructure.Tests.</summary>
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
        // Deliberately not a `TryGetValue(...) ? value : null` ternary: byte[]'s implicit
        // conversion to ReadOnlyMemory<byte> turns a null array into an *empty* (non-null)
        // ReadOnlyMemory before it ever reaches the Nullable<ReadOnlyMemory<byte>> wrapper, so a
        // missing key would incorrectly come back as "present but empty" instead of null.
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
