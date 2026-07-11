namespace TradingBot.Application.Security;

/// <summary>Port for resolving the current OS identity. Infrastructure implements this against
/// <see cref="System.Security.Principal.WindowsIdentity"/>.</summary>
public interface IWindowsIdentityProvider
{
    public WindowsPrincipalInfo GetCurrentIdentity();
}
