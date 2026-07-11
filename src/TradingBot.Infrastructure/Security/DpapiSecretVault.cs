using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Security;

/// <summary>
/// <see cref="ISecretVault"/> backed by Windows DPAPI (<see cref="ProtectedData"/>,
/// <see cref="DataProtectionScope.CurrentUser"/>): every secret is encrypted such that only the
/// same Windows user profile that wrote it can decrypt it, satisfying the "never store or log
/// secrets in plaintext" non-negotiable rule. Each secret is one file on disk holding only
/// ciphertext; the encrypted blobs never pass through the plaintext-typed API surface — callers
/// interact with plaintext bytes only in memory, in the caller's own process.
/// </summary>
/// <remarks>
/// Storage medium is the local filesystem in this stage; stage 06 migrates the storage medium
/// to the audited SQLite database while keeping this exact DPAPI encryption boundary and the
/// <see cref="ISecretVault"/> contract unchanged (see ADR 0005). Deliberately does not log
/// anything — Infrastructure has no logging plumbing until stage 07, and adding ad hoc logging
/// here before the redaction guarantees of stage 07 exist would risk an accidental plaintext or
/// even ciphertext leak into a log sink.
/// </remarks>
public sealed partial class DpapiSecretVault : ISecretVault
{
    // Non-secret, application-specific domain-separation entropy. This is NOT a security
    // boundary by itself — DPAPI CurrentUser scope is the actual protection — it only stops a
    // ciphertext blob written by a different DPAPI-using application on the same profile from
    // being misinterpreted as one of ours.
    private static readonly byte[] Entropy = "TradingBot.SecretVault.v1"u8.ToArray();

    private static readonly Regex KeyPattern = ValidKeyPattern();

    private readonly string _rootDirectory;

    public DpapiSecretVault(SecretVaultOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _rootDirectory = options.RootDirectory;
    }

    public Task StoreAsync(string key, ReadOnlyMemory<byte> plaintext, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);
        Directory.CreateDirectory(_rootDirectory);

        byte[] ciphertext = ProtectedData.Protect(plaintext.ToArray(), Entropy, DataProtectionScope.CurrentUser);

        return File.WriteAllBytesAsync(path, ciphertext, cancellationToken);
    }

    public async Task<ReadOnlyMemory<byte>?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);

        if (!File.Exists(path))
        {
            return null;
        }

        byte[] ciphertext = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        byte[] plaintext = ProtectedData.Unprotect(ciphertext, Entropy, DataProtectionScope.CurrentUser);
        return plaintext;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListKeysAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_rootDirectory))
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        IReadOnlyList<string> keys = [.. Directory
            .EnumerateFiles(_rootDirectory, "*.secret")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()];

        return Task.FromResult(keys);
    }

    /// <summary>
    /// Maps a vault key to a filesystem path, rejecting anything that isn't a simple, bounded
    /// identifier. This is a path-traversal guard: an unvalidated key like <c>"../../evil"</c>
    /// must never be allowed to resolve outside <see cref="_rootDirectory"/>.
    /// </summary>
    private string ResolvePath(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || !KeyPattern.IsMatch(key))
        {
            throw new ArgumentException(
                $"'{key}' is not a valid vault key; expected 1-100 chars matching [A-Za-z0-9_-].", nameof(key));
        }

        return Path.Combine(_rootDirectory, key + ".secret");
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,100}$")]
    private static partial Regex ValidKeyPattern();
}
