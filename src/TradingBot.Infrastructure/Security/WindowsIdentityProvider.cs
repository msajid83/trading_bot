using System.Security.Principal;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Security;

/// <summary><see cref="IWindowsIdentityProvider"/> backed by
/// <see cref="System.Security.Principal.WindowsIdentity"/>.</summary>
public sealed class WindowsIdentityProvider : IWindowsIdentityProvider
{
    public WindowsPrincipalInfo GetCurrentIdentity()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();

        string sid = identity.User?.Value
            ?? throw new InvalidOperationException("Current Windows identity has no security identifier.");

        return new WindowsPrincipalInfo(sid, identity.Name);
    }
}
