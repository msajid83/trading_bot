using Microsoft.Win32.SafeHandles;
using TradingBot.Application.Security;
using TradingBot.Domain.Security;

namespace TradingBot.Infrastructure.Security;

/// <summary>
/// <see cref="IOwnerCredentialVerifier"/> that re-validates the supplied secret as the current
/// Windows account's password via the <c>LogonUser</c> Win32 API (<c>LOGON32_LOGON_NETWORK</c>,
/// which validates credentials without creating an interactive logon session or touching the
/// profile). A successful call proves the caller still knows the Windows password for the
/// account named by <see cref="UserIdentity.DisplayName"/> — this is what makes owner
/// re-authentication genuinely "Windows identity" re-verification rather than a separately
/// invented credential store.
/// </summary>
/// <remarks>
/// <c>LogonUser</c> takes the password as a marshaled <see cref="string"/>; unlike a
/// <see cref="System.Security.SecureString"/>-based API (deprecated across .NET), this string
/// cannot be proactively zeroed and is left for the garbage collector, which is an accepted,
/// documented trade-off of using the classic Win32 logon API — see ADR 0005.
/// </remarks>
public sealed class WindowsLogonOwnerCredentialVerifier : IOwnerCredentialVerifier
{
    private readonly IWin32LogonInvoker _invoker;

    public WindowsLogonOwnerCredentialVerifier()
        : this(new Win32LogonInvoker())
    {
    }

    internal WindowsLogonOwnerCredentialVerifier(IWin32LogonInvoker invoker)
    {
        _invoker = invoker;
    }

    public Task<bool> VerifyAsync(UserIdentity subject, ReadOnlyMemory<char> suppliedSecret, CancellationToken cancellationToken)
    {
        (string? domain, string username) = ParseAccountName(subject.DisplayName);
        string password = new(suppliedSecret.Span);

        bool success = _invoker.TryLogon(username, domain, password, out SafeAccessTokenHandle token);

        using (token)
        {
            return Task.FromResult(success);
        }
    }

    /// <summary>Splits a Windows account name of the form <c>"DOMAIN\username"</c> into its
    /// parts; a bare name (no domain separator) is treated as a local account.</summary>
    private static (string? Domain, string Username) ParseAccountName(string accountName)
    {
        int separatorIndex = accountName.IndexOf('\\');

        return separatorIndex < 0
            ? (null, accountName)
            : (accountName[..separatorIndex], accountName[(separatorIndex + 1)..]);
    }
}
