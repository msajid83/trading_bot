using TradingBot.Domain.Security;

namespace TradingBot.Application.Security;

/// <summary>
/// Port for re-verifying that whoever is currently at the keyboard is still able to prove they
/// are the named owner — the actual mechanism (Infrastructure) re-validates the supplied secret
/// against Windows itself, so this is genuinely "Windows identity" re-authentication rather than
/// a separately invented password store.
/// </summary>
public interface IOwnerCredentialVerifier
{
    /// <summary>
    /// Verifies <paramref name="suppliedSecret"/> for <paramref name="subject"/>. Implementations
    /// must never log or persist the supplied secret. The caller (<c>OwnerReauthenticationService</c>)
    /// is responsible for clearing/zeroing the buffer after this call returns.
    /// </summary>
    public Task<bool> VerifyAsync(UserIdentity subject, ReadOnlyMemory<char> suppliedSecret, CancellationToken cancellationToken);
}
