using Microsoft.Win32.SafeHandles;
using TradingBot.Infrastructure.Security;

namespace TradingBot.Infrastructure.Tests.Security;

/// <summary>Scriptable <see cref="IWin32LogonInvoker"/> test double — lets
/// <see cref="WindowsLogonOwnerCredentialVerifier"/>'s logic be unit tested without a real
/// Windows account password.</summary>
internal sealed class FakeWin32LogonInvoker(bool shouldSucceed) : IWin32LogonInvoker
{
    public string? LastUsername { get; private set; }

    public string? LastDomain { get; private set; }

    public string? LastPassword { get; private set; }

    public bool TryLogon(string username, string? domain, string password, out SafeAccessTokenHandle token)
    {
        LastUsername = username;
        LastDomain = domain;
        LastPassword = password;

        token = SafeAccessTokenHandle.InvalidHandle;
        return shouldSucceed;
    }
}
