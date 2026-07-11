using Microsoft.Win32.SafeHandles;

namespace TradingBot.Infrastructure.Security;

/// <summary>Production <see cref="IWin32LogonInvoker"/>: calls the real <c>LogonUser</c> Win32
/// API.</summary>
internal sealed class Win32LogonInvoker : IWin32LogonInvoker
{
    public bool TryLogon(string username, string? domain, string password, out SafeAccessTokenHandle token) =>
        NativeMethods.LogonUser(
            username,
            domain,
            password,
            NativeMethods.Logon32LogonNetwork,
            NativeMethods.Logon32ProviderDefault,
            out token);
}
