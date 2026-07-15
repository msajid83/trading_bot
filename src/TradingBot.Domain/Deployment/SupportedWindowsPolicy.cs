using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Deployment;

/// <summary>The minimum Windows version this build supports. <see cref="Default"/> is Windows 10,
/// version 1809 (build 17763) — the oldest still-serviced Long-Term Servicing Channel release at
/// the time this stage was implemented, comfortably within .NET 10's own supported-OS floor
/// (Windows 10 1607+), and a defensible "if it's not still receiving Windows security updates, this
/// platform does not support running capital-controlling software on it" baseline.</summary>
public sealed record SupportedWindowsPolicy
{
    private SupportedWindowsPolicy(WindowsVersionInfo minimumVersion)
    {
        MinimumVersion = minimumVersion;
    }

    public WindowsVersionInfo MinimumVersion { get; }

    public static SupportedWindowsPolicy Create(WindowsVersionInfo minimumVersion)
    {
        Guard.AgainstNull(minimumVersion, nameof(minimumVersion));
        return new SupportedWindowsPolicy(minimumVersion);
    }

    public static SupportedWindowsPolicy Default { get; } = Create(WindowsVersionInfo.Create(10, 0, 17763));
}
