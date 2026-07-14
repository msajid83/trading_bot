namespace TradingBot.Application.Security;

/// <summary>Port for resolving a stable identifier for the machine this process is running on —
/// what <see cref="Domain.Security.MachineBoundUnlock"/> binds a live-trading unlock grant to.
/// Kept as an opaque string, the same way <see cref="IWindowsIdentityProvider"/> keeps a Windows
/// SID opaque: the Domain layer needs an equality-comparable identifier, never the platform-specific
/// mechanism that produced it.</summary>
public interface IMachineIdentityProvider
{
    public string GetMachineId();
}
