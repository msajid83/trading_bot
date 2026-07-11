using Microsoft.Win32.SafeHandles;

namespace TradingBot.Infrastructure.Security;

/// <summary>
/// Narrow seam around the raw <c>LogonUser</c> P/Invoke so
/// <see cref="WindowsLogonOwnerCredentialVerifier"/>'s error-handling and lifetime logic can be
/// unit tested without a real Windows account password.
/// </summary>
internal interface IWin32LogonInvoker
{
    public bool TryLogon(string username, string? domain, string password, out SafeAccessTokenHandle token);
}
